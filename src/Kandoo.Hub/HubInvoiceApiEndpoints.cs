using System.Text;
using System.Text.Json;
using Kandoo.Core;

namespace Kandoo.Hub;

public sealed record HubInvoiceDraftRequest(
    string? OperationId,
    string? ServiceType,
    string? CustomerPhone,
    string? ExternalInvoiceNumber,
    bool? CustomerPhoneDeclined = null);

public sealed record HubInvoiceItemRequest(
    string? OperationId,
    string? ServiceType,
    string? Description,
    long? QuantityMillis,
    long? UnitPriceRials,
    string? ProductId);

public sealed record HubInvoicePaymentRequest(string? Type, long? Amount);

public sealed record HubInvoiceRevokeRequest(string? OperationId, string? Reason);

public sealed record HubInvoiceIssueRequest(
    string? OperationId,
    string? ServiceType,
    bool Print = false,
    string? CustomerName = null,
    IReadOnlyList<HubInvoicePaymentRequest>? Payments = null,
    long? RemainingBalance = null);

public sealed record HubInvoicePrintResult(string Status);

public interface IHubInvoicePrintAdapter
{
    Task<HubInvoicePrintResult> PrintAsync(Guid storeId, Guid invoiceId, CancellationToken cancellationToken = default);
}

/// <summary>Default no-device adapter; issuance never depends on physical print availability.</summary>
public sealed class DisabledHubInvoicePrintAdapter : IHubInvoicePrintAdapter
{
    public Task<HubInvoicePrintResult> PrintAsync(Guid storeId, Guid invoiceId, CancellationToken cancellationToken = default) =>
        Task.FromResult(new HubInvoicePrintResult("PRINT_ADAPTER_DISABLED"));
}

public static partial class HubApiFirstEndpoints
{
    private static void MapInvoiceApi(WebApplication app)
    {
        app.MapGet("/v1/stores/{store_id}/service-types", (
            Guid store_id,
            HttpContext context,
            IHubAccessStore access,
            IClock clock) =>
        {
            var auth = Authenticate(context, store_id, access, clock);
            if (!auth.IsAuthenticated)
            {
                return AuthError(auth.Code);
            }

            return Results.Json(new
            {
                status = "OK",
                items = new[]
                {
                    new { service_type = "SALE", enabled = true, disabled_error = (string?)null },
                    new { service_type = "RENTAL", enabled = false, disabled_error = (string?)"SERVICE_TYPE_DISABLED" },
                    new { service_type = "OTHER", enabled = false, disabled_error = (string?)"SERVICE_TYPE_DISABLED" }
                }
            }, HubJson.Options);
        });

        app.MapGet("/v1/stores/{store_id}/invoices", (
            Guid store_id,
            bool? customer_phone_declined,
            string? sms_status,
            int? limit,
            string? cursor,
            HttpContext context,
            IHubAccessStore access,
            IClock clock,
            IHubStore hubStore,
            SqliteHubStore sqliteStore) =>
        {
            var auth = Authenticate(context, store_id, access, clock);
            if (!auth.IsAuthenticated)
            {
                return AuthError(auth.Code);
            }

            if (sms_status is not null &&
                !InvoiceListCursor.SmsStatuses.Contains(sms_status, StringComparer.Ordinal))
            {
                return HubHttp.Error(400, "VALIDATION_ERROR", "sms_status must be WRITTEN, NO_CUSTOMER_PHONE, or WRITE_FAILED.", "FIX_REQUEST");
            }

            if (limit is < 1 or > 100)
            {
                return HubHttp.Error(400, "VALIDATION_ERROR", "limit must be between 1 and 100.", "FIX_REQUEST");
            }

            // C-99 device scoping (M-020 item 1): a SELLER lists the invoices of his own
            // device only; OPERATOR and MANAGER list the whole store.
            var level = HubLevelGuard.EffectiveLevel(auth.Device);
            var deviceScoped = !HubLevelGuard.AtLeast(level, HubOperatorLevel.Operator);

            int offset;
            try
            {
                offset = InvoiceListCursor.Decode(store_id, customer_phone_declined, sms_status, deviceScoped, cursor);
            }
            catch (ArgumentException exception)
            {
                return QueryError(exception);
            }

            IEnumerable<Invoice> query = sqliteStore.ListInvoices(store_id);
            if (deviceScoped)
            {
                query = query.Where(invoice => invoice.CreatedByDeviceId == auth.Session!.DeviceId);
            }

            if (customer_phone_declined is bool declinedFilter)
            {
                query = query.Where(invoice => invoice.CustomerPhoneDeclined == declinedFilter);
            }

            if (sms_status is string smsFilter)
            {
                query = query.Where(invoice => string.Equals(invoice.SmsStatus, smsFilter, StringComparison.Ordinal));
            }

            var ordered = query.OrderBy(invoice => invoice.CreatedAt).ThenBy(invoice => invoice.InvoiceId).ToArray();
            var pageLimit = limit ?? 50;
            var items = ordered.Skip(offset).Take(pageLimit).ToArray();
            var nextOffset = offset + items.Length;
            var nextCursor = nextOffset < ordered.Length
                ? InvoiceListCursor.Encode(store_id, customer_phone_declined, sms_status, deviceScoped, nextOffset)
                : null;

            var phoneByInvoice = hubStore.GetDraftLocks()
                .Where(@lock => @lock.StoreId == store_id)
                .GroupBy(@lock => @lock.InvoiceId)
                .ToDictionary(group => group.Key, group => group.First().CustomerPhone);
            return Results.Json(new
            {
                status = "OK",
                items = items.Select(invoice => InvoiceListItem(invoice, phoneByInvoice)).ToArray(),
                total_count = ordered.Length,
                next_cursor = nextCursor,
                device_scoped = deviceScoped,
                currency = HubInvoiceCurrency.Body
            }, HubJson.Options);
        });

        app.MapPost("/v1/stores/{store_id}/invoices/drafts", (
            Guid store_id,
            HubInvoiceDraftRequest? request,
            HttpContext context,
            IHubAccessStore access,
            IClock clock,
            HubOperationService operations) =>
        {
            var auth = Authenticate(context, store_id, access, clock);
            if (!auth.IsAuthenticated)
            {
                return AuthError(auth.Code);
            }

            if (request is null || string.IsNullOrWhiteSpace(request.OperationId))
            {
                return HubHttp.Error(400, "VALIDATION_ERROR", "operation_id, service_type, and a customer number or the customer_phone_declined flag are required.");
            }

            // M-021 §2.1: customer_phone_declined=true means NO customer number. The number
            // and the flag are mutually exclusive; without the flag the number stays required.
            if (request.CustomerPhoneDeclined == true)
            {
                if (!string.IsNullOrWhiteSpace(request.CustomerPhone))
                {
                    return HubHttp.Error(400, "VALIDATION_ERROR", "customer_phone must be omitted when customer_phone_declined is true.");
                }
            }
            else if (string.IsNullOrWhiteSpace(request.CustomerPhone))
            {
                return HubHttp.Error(400, "VALIDATION_ERROR", "operation_id, service_type, and customer_phone are required.");
            }

            if (ServiceTypeError(request.ServiceType) is { } disabled)
            {
                return disabled;
            }

            var values = new Dictionary<string, object?>
            {
                ["service_type"] = "SALE"
            };
            if (request.CustomerPhoneDeclined == true)
            {
                values["customer_phone_declined"] = true;
            }
            else
            {
                // PM 2026-12-19: a typed Iranian number (09123456789) used to reach the lock
                // manager unchanged, which threw ArgumentException and ended in HTTP 500.
                var customerPhone = CustomerPhoneFormat.Normalize(request.CustomerPhone);
                if (customerPhone is null)
                {
                    return HubHttp.Error(400, "VALIDATION_ERROR", "customer_phone must be a valid mobile number, for example 09123456789 or +989123456789.", "FIX_REQUEST");
                }

                values["customer_phone"] = customerPhone;
            }

            if (request.ExternalInvoiceNumber is not null)
            {
                values["external_invoice_number"] = request.ExternalInvoiceNumber;
            }

            HubOperationResult result;
            try
            {
                result = Submit(
                    store_id, auth.Session!, operations, request.OperationId, "invoice.draft_create", HubJson.Element(values));
            }
            catch (ArgumentException)
            {
                // A rejected input is a client error, never an unhandled 500.
                return HubHttp.Error(400, "VALIDATION_ERROR", "The draft request contains an invalid value.", "FIX_REQUEST");
            }

            return OperationWithCurrency(result);
        });

        app.MapPost("/v1/stores/{store_id}/invoices/{invoice_id}/items", (
            Guid store_id,
            Guid invoice_id,
            HubInvoiceItemRequest? request,
            HttpContext context,
            IHubAccessStore access,
            IClock clock,
            HubOperationService operations) =>
        {
            var auth = Authenticate(context, store_id, access, clock);
            if (!auth.IsAuthenticated)
            {
                return AuthError(auth.Code);
            }

            if (request is null || string.IsNullOrWhiteSpace(request.OperationId) || string.IsNullOrWhiteSpace(request.Description) ||
                request.QuantityMillis is null || request.UnitPriceRials is null)
            {
                return HubHttp.Error(400, "VALIDATION_ERROR", "operation_id, service_type, description, quantity, and price are required.");
            }

            if (ServiceTypeError(request.ServiceType) is { } disabled)
            {
                return disabled;
            }

            long lineTotal;
            try
            {
                var quantity = request.QuantityMillis.Value;
                var price = request.UnitPriceRials.Value;
                if (quantity <= 0 || price < 0)
                {
                    return HubHttp.Error(400, "VALIDATION_ERROR", "Quantity must be positive and price must be non-negative.");
                }

                var scaled = checked(quantity * price);
                if (scaled % 1000 != 0)
                {
                    return HubHttp.Error(400, "VALIDATION_ERROR", "The exact line total must be an integer number of Rials.");
                }

                lineTotal = scaled / 1000;
            }
            catch (OverflowException)
            {
                return HubHttp.Error(400, "VALIDATION_ERROR", "The line total is outside the signed integer range.");
            }

            var values = new Dictionary<string, object?>
            {
                ["invoice_id"] = invoice_id,
                ["description"] = request.Description,
                ["quantity_millis"] = request.QuantityMillis.Value,
                ["unit_price_rials"] = request.UnitPriceRials.Value,
                ["line_total_rials"] = lineTotal,
                ["service_type"] = "SALE"
            };
            if (request.ProductId is not null)
            {
                values["product_id"] = request.ProductId;
            }

            var result = Submit(
                store_id, auth.Session!, operations, request.OperationId, "invoice.item_add", HubJson.Element(values));
            return OperationWithCurrency(result);
        });

        app.MapPost("/v1/stores/{store_id}/invoices/{invoice_id}/issue", async (
            Guid store_id,
            Guid invoice_id,
            HubInvoiceIssueRequest? request,
            HttpContext context,
            IHubAccessStore access,
            IClock clock,
            HubOperationService operations,
            IHubInvoicePrintAdapter printer,
            CancellationToken cancellationToken) =>
        {
            var auth = Authenticate(context, store_id, access, clock);
            if (!auth.IsAuthenticated)
            {
                return AuthError(auth.Code);
            }

            if (request is null || string.IsNullOrWhiteSpace(request.OperationId))
            {
                return HubHttp.Error(400, "VALIDATION_ERROR", "operation_id and service_type are required.");
            }

            if (ServiceTypeError(request.ServiceType) is { } disabled)
            {
                return disabled;
            }

            if (request.CustomerName is not null && string.IsNullOrWhiteSpace(request.CustomerName))
            {
                return HubHttp.Error(400, "VALIDATION_ERROR", "Recorded customer_name must not be blank.");
            }

            if (request.Payments is not null && request.Payments.Any(payment =>
                    payment is null ||
                    payment.Type is not ("card-reader" or "card-to-card" or "cash" or "credit") ||
                    payment.Amount is null))
            {
                return HubHttp.Error(400, "VALIDATION_ERROR", "Recorded payments require a supported type and integer amount.");
            }

            var values = new Dictionary<string, object?>
            {
                ["invoice_id"] = invoice_id,
                ["service_type"] = "SALE"
            };
            if (request.CustomerName is not null) values["customer_name"] = request.CustomerName;
            if (request.Payments is not null)
            {
                values["payments"] = request.Payments.Select(payment => new
                {
                    type = payment.Type,
                    amount = payment.Amount!.Value
                }).ToArray();
            }

            if (request.RemainingBalance is not null) values["remaining_balance"] = request.RemainingBalance.Value;
            var result = Submit(
                store_id, auth.Session!, operations, request.OperationId, "invoice.issue",
                HubJson.Element(values));
            var printStatus = request.Print ? "NOT_ATTEMPTED" : "NOT_REQUESTED";
            if (request.Print && result.Body.Status == "SUCCEEDED")
            {
                try
                {
                    printStatus = (await printer.PrintAsync(store_id, invoice_id, cancellationToken)).Status;
                }
                catch (InvalidOperationException)
                {
                    printStatus = "PRINT_FAILED";
                }
            }

            return OperationWithPrint(result, request.Print, printStatus);
        });

        app.MapPost("/v1/stores/{store_id}/invoices/{invoice_id}/revoke", (
            Guid store_id,
            Guid invoice_id,
            HubInvoiceRevokeRequest? request,
            HttpContext context,
            IHubAccessStore access,
            IClock clock,
            HubOperationService operations) =>
        {
            var auth = Authenticate(context, store_id, access, clock);
            if (!auth.IsAuthenticated)
            {
                return AuthError(auth.Code);
            }

            // Revoking an issued financial document is a manager-level action.
            var revocationPermission = HubLevelGuard.Reject(
                access.GetDevices(store_id).SingleOrDefault(device => device.DeviceId == auth.Session!.DeviceId),
                HubOperatorLevel.Manager);
            if (revocationPermission is not null)
            {
                return revocationPermission;
            }

            if (request is null || string.IsNullOrWhiteSpace(request.OperationId) ||
                string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length > 500)
            {
                return HubHttp.Error(400, "VALIDATION_ERROR", "operation_id and a reason of 1-500 characters are required.");
            }

            var payload = HubJson.Element(new
            {
                invoice_id,
                reason = request.Reason.Trim()
            });
            var result = Submit(
                store_id, auth.Session!, operations, request.OperationId, "invoice.revoke", payload);
            return OperationWithCurrency(result);
        });
    }

    private static IResult? ServiceTypeError(string? serviceType)
    {
        if (serviceType == "SALE")
        {
            return null;
        }

        return serviceType is "RENTAL" or "OTHER"
            ? HubHttp.Error(501, "SERVICE_TYPE_DISABLED", "Only Sale is active in the MVP.", "ENABLE_SERVICE_TYPE")
            : HubHttp.Error(400, "VALIDATION_ERROR", "service_type must be SALE, RENTAL, or OTHER.", "FIX_REQUEST");
    }

    private static IResult OperationWithPrint(HubOperationResult result, bool requested, string printStatus) => Results.Json(new
    {
        status = result.Body.Status,
        result_status = result.Body.ResultStatus,
        operation_seq = result.Body.OperationSeq,
        request_hash = result.Body.RequestHash,
        idempotent_replay = result.Body.IdempotentReplay,
        response = result.Body.Response,
        print = new { requested, status = printStatus },
        currency = HubInvoiceCurrency.Body
    }, HubJson.Options, statusCode: result.HttpStatus);

    /// <summary>
    /// C-99 list body. The customer number comes from the invoice's draft lock and is
    /// reported only for a draft that HAD one; a phone-declined invoice reports null
    /// and never exposes its internal per-draft lock key (M-021 §2.1). payable_rials is
    /// the deterministic sum of the invoice's line totals (same aggregate as the stats
    /// and accounting reads), zero for an invoice without items.
    /// </summary>
    private static object InvoiceListItem(Invoice invoice, IReadOnlyDictionary<Guid, string> phoneByInvoice) => new
    {
        invoice_id = invoice.InvoiceId,
        status = invoice.Status.ToString().ToUpperInvariant(),
        display_number = invoice.DisplayNumber,
        created_at = invoice.CreatedAt,
        payable_rials = invoice.Items.Aggregate(0L, (sum, item) => checked(sum + item.LineTotalRials)),
        created_by_device_id = invoice.CreatedByDeviceId,
        external_invoice_number = invoice.ExternalInvoiceNumber,
        customer_phone_declined = invoice.CustomerPhoneDeclined,
        customer_phone = invoice.CustomerPhoneDeclined
            ? null
            : phoneByInvoice.TryGetValue(invoice.InvoiceId, out var phone) ? phone : null,
        sms_status = invoice.SmsStatus,
        revoked_at = invoice.RevokedAt,
        revocation_reason = invoice.RevocationReason,
        revoked_by_device_id = invoice.RevokedByDeviceId,
        revocation_operation_id = invoice.RevocationOperationId
    };

    /// <summary>Offset cursor for the C-99 invoice list, signed like the product-list cursor.</summary>
    internal static class InvoiceListCursor
    {
        public static readonly string[] SmsStatuses = { "WRITTEN", "NO_CUSTOMER_PHONE", "WRITE_FAILED" };

        private sealed record State(
            Guid StoreId, bool? Declined, string? SmsStatus, bool DeviceScoped, int Offset, string Signature);

        public static string Encode(Guid storeId, bool? declined, string? smsStatus, bool deviceScoped, int offset)
        {
            var state = new State(storeId, declined, smsStatus, deviceScoped, offset, Signature(storeId, declined, smsStatus, deviceScoped, offset));
            var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(state, HubJson.Options));
            return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        public static int Decode(Guid storeId, bool? declined, string? smsStatus, bool deviceScoped, string? cursor)
        {
            if (string.IsNullOrWhiteSpace(cursor))
            {
                return 0;
            }

            try
            {
                var base64 = cursor.Replace('-', '+').Replace('_', '/');
                base64 = base64.PadRight(base64.Length + ((4 - (base64.Length % 4)) % 4), '=');
                var state = JsonSerializer.Deserialize<State>(Encoding.UTF8.GetString(Convert.FromBase64String(base64)), HubJson.Options)
                    ?? throw new ArgumentException("CURSOR_INVALID");
                if (state.StoreId != storeId || state.Declined != declined ||
                    !string.Equals(state.SmsStatus, smsStatus, StringComparison.Ordinal) ||
                    state.DeviceScoped != deviceScoped || state.Offset < 0 ||
                    state.Signature != Signature(storeId, declined, smsStatus, deviceScoped, state.Offset))
                {
                    throw new ArgumentException("CURSOR_INVALID");
                }

                return state.Offset;
            }
            catch (Exception exception) when (exception is FormatException or JsonException or ArgumentException)
            {
                throw new ArgumentException("CURSOR_INVALID", nameof(cursor));
            }
        }

        private static string Signature(Guid storeId, bool? declined, string? smsStatus, bool deviceScoped, int offset) =>
            CanonicalJson.Sha256Hex(HubJson.Element(new
            {
                store_id = storeId,
                customer_phone_declined = declined,
                sms_status = smsStatus,
                device_scoped = deviceScoped,
                offset,
                kind = "INVOICES"
            }));
    }
}
