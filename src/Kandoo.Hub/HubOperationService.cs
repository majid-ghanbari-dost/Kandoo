using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Kandoo.Core;

namespace Kandoo.Hub;

public sealed class HubOperationService
{
    private readonly object _gate = new();
    private readonly IHubStore _store;
    private readonly IHubAccessStore _access;
    private readonly IClock _clock;
    private readonly DraftLockManager _locks;
    private readonly HubReplicationOptions _replicationOptions;

    public HubOperationService(IHubStore store, IHubAccessStore access, IClock clock, HubReplicationOptions replicationOptions)
    {
        _store = store;
        _access = access;
        _clock = clock;
        _replicationOptions = replicationOptions ?? throw new ArgumentNullException(nameof(replicationOptions));
        _locks = new DraftLockManager(clock);
        _locks.ReplaceForPersistence(store.GetDraftLocks());
    }

    public HubOperationResult Submit(Guid routeStoreId, HubSession session, HubOperationRequest transport)
    {
        lock (_gate)
        {
            var validation = ValidateEnvelope(routeStoreId, session, transport);
            if (validation is not null)
            {
                return validation;
            }

            var request = new OperationRequest(
                transport.StoreId!.Value,
                transport.DeviceId!.Value,
                transport.OperationId!,
                transport.OperationType!,
                transport.BaseVersion,
                transport.Payload.Clone());

            PrepareTimeout(request);
            OperationResult result;
            try
            {
                result = _store.Execute(request, transaction => ExecuteDomain(request, transaction));
            }
            catch
            {
                ReloadLocks();
                throw;
            }

            if (result.Status == OperationExecutionStatus.OperationIdConflict)
            {
                return new HubOperationResult(409, new HubOperationReply(
                    "OPERATION_ID_CONFLICT", "REJECTED", null, request.RequestHash, false, Empty()));
            }

            var stored = JsonSerializer.Deserialize<StoredOperationResponse>(result.Response!, HubJson.Options)!;
            return new HubOperationResult(
                HttpStatus(stored.Status),
                new HubOperationReply(
                    stored.Status,
                    stored.ResultStatus,
                    result.OperationSeq,
                    request.RequestHash,
                    result.IsReplay,
                    stored.Response));
        }
    }

    public DraftLock? GetLock(Guid storeId, string phone)
    {
        lock (_gate)
        {
            var current = _locks.Get(storeId, phone);
            PersistTimeout(current);
            return current;
        }
    }

    public bool Revoke(Guid storeId, Guid deviceId, Guid ownerUserId)
    {
        lock (_gate)
        {
            _locks.Disconnect(deviceId);
            var revoked = _access.RevokeDevice(storeId, deviceId, ownerUserId, _clock.UtcNow);
            ReloadLocks();
            return revoked;
        }
    }

    public int Disconnect(Guid storeId, Guid deviceId)
    {
        lock (_gate)
        {
            _locks.Disconnect(deviceId);
            var released = _access.DisconnectDevice(storeId, deviceId, _clock.UtcNow);
            ReloadLocks();
            return released;
        }
    }

    private string ExecuteDomain(OperationRequest request, IHubTransaction transaction)
    {
        try
        {
            return request.OperationType switch
            {
                "product.update" => UpdateProduct(request, transaction),
                "invoice.draft_create" => CreateDraft(request, transaction),
                "invoice.item_add" => AddItem(request, transaction),
                "invoice.issue" => Issue(request, transaction),
                "invoice.cancel" => Cancel(request, transaction),
                "invoice.revoke" => RevokeInvoice(request, transaction),
                _ => Rejected("OPERATION_TYPE_UNSUPPORTED")
            };
        }
        catch (DraftLockException exception)
        {
            return Rejected(exception.Code);
        }
        catch (DomainException exception)
        {
            return Rejected(exception.Code);
        }
        catch (OverflowException)
        {
            return Rejected("VALIDATION_ERROR");
        }
    }

    private string UpdateProduct(OperationRequest request, IHubTransaction transaction)
    {
        var productId = RequiredString(request.Payload, "product_id");
        var current = transaction.GetProduct(request.StoreId, productId);
        if (current is null)
        {
            return Rejected("PRODUCT_NOT_FOUND");
        }

        if (request.BaseVersion is null || request.BaseVersion != current.Version)
        {
            return Rejected("VERSION_CONFLICT", new
            {
                current_version = current.Version,
                product = ProductProjection(current)
            });
        }

        var name = current.Name;
        var normalizedName = current.NormalizedName;
        var similarityKey = current.SimilarityKey;
        if (request.Payload.TryGetProperty("name", out _))
        {
            name = RequiredString(request.Payload, "name").Trim();
            normalizedName = ProductNameNormalizer.Normalize(name);
            similarityKey = ProductNameNormalizer.SimilarityKey(name);
        }

        var category = current.Category;
        var hasType = request.Payload.TryGetProperty("type", out _);
        var hasCategory = request.Payload.TryGetProperty("category", out _);
        if (hasType && hasCategory)
        {
            var type = OptionalString(request.Payload, "type");
            if (type != OptionalString(request.Payload, "category"))
            {
                throw new DomainException("VALIDATION_ERROR");
            }

            category = type;
        }
        else if (hasType)
        {
            category = OptionalString(request.Payload, "type");
        }
        else if (hasCategory)
        {
            category = OptionalString(request.Payload, "category");
        }

        var color = request.Payload.TryGetProperty("color", out _)
            ? OptionalString(request.Payload, "color")
            : current.Color;
        var price = current.UnitPriceRials;
        if (request.Payload.TryGetProperty("unit_price_rials", out var priceElement))
        {
            if (priceElement.ValueKind != JsonValueKind.Number || !priceElement.TryGetInt64(out price) || price < 0)
            {
                throw new DomainException("VALIDATION_ERROR");
            }
        }

        var purchasePrice = current.PurchasePriceRials;
        if (request.Payload.TryGetProperty("purchase_price_rials", out var purchasePriceElement))
        {
            if (purchasePriceElement.ValueKind == JsonValueKind.Null)
            {
                purchasePrice = null;
            }
            else if (purchasePriceElement.ValueKind != JsonValueKind.Number ||
                     !purchasePriceElement.TryGetInt64(out var suppliedPurchasePrice) || suppliedPurchasePrice < 0)
            {
                throw new DomainException("VALIDATION_ERROR");
            }
            else
            {
                purchasePrice = suppliedPurchasePrice;
            }
        }

        // M-028 §4/§5: the barcode is an editable field of the product (a scanner types it in).
        var barcode = current.Barcode;
        if (request.Payload.TryGetProperty("barcode", out var barcodeElement))
        {
            barcode = barcodeElement.ValueKind switch
            {
                JsonValueKind.Null => null,
                JsonValueKind.String => string.IsNullOrWhiteSpace(barcodeElement.GetString())
                    ? null
                    : barcodeElement.GetString()!.Trim(),
                _ => throw new DomainException("VALIDATION_ERROR")
            };
        }

        var specification = current.Specification;
        if (request.Payload.TryGetProperty("specification", out var specificationElement))
        {
            specification = specificationElement.ValueKind == JsonValueKind.Null
                ? null
                : specificationElement.GetString() ?? throw new DomainException("VALIDATION_ERROR");
        }

        // M-024 §5 / PRODUCT-LOGIC §4: an edit must be able to move a product between groups.
        // Before this a group_id in the payload was accepted and silently ignored, so the edit
        // reported success while the saved group stayed as it was.
        var groupId = current.GroupId;
        if (request.Payload.TryGetProperty("group_id", out var groupElement))
        {
            if (groupElement.ValueKind == JsonValueKind.Null)
            {
                groupId = null;
            }
            else if (groupElement.ValueKind != JsonValueKind.String)
            {
                throw new DomainException("VALIDATION_ERROR");
            }
            else
            {
                var suppliedGroupId = groupElement.GetString();
                suppliedGroupId = string.IsNullOrWhiteSpace(suppliedGroupId) ? null : suppliedGroupId.Trim();
                if (suppliedGroupId is not null &&
                    transaction.GetProductGroup(request.StoreId, suppliedGroupId) is null)
                {
                    return Rejected("UNKNOWN_GROUP");
                }

                groupId = suppliedGroupId;
            }
        }

        IReadOnlyList<ProductOperatorField>? operatorFields = null;
        if (request.Payload.TryGetProperty("operator_fields", out var fieldsElement))
        {
            if (fieldsElement.ValueKind != JsonValueKind.Array)
            {
                throw new DomainException("VALIDATION_ERROR");
            }

            try
            {
                var fields = JsonSerializer.Deserialize<ProductOperatorField[]>(fieldsElement.GetRawText(), HubJson.Options)
                    ?? throw new DomainException("VALIDATION_ERROR");
                operatorFields = ProductRegistrationInput.ValidateOperatorFields(fields);
            }
            catch (Exception exception) when (exception is JsonException or ArgumentException)
            {
                throw new DomainException("VALIDATION_ERROR");
            }
        }

        var currentStock = transaction.GetInventoryEvents()
            .Where(value => value.StoreId == request.StoreId && value.ProductId == productId)
            .Aggregate(0L, (stock, value) => checked(stock + value.QuantityDeltaMillis));
        // M-028 §7: editing the quantity no longer demands a typed reason. The reason is OPTIONAL and
        // picked from quick choices; the Hub still records who/when/old/new and the source.
        var stockReason = StockEditReasons.ManualEdit;
        if (request.Payload.TryGetProperty("stock_reason", out var reasonElement))
        {
            if (reasonElement.ValueKind == JsonValueKind.Null)
            {
                stockReason = StockEditReasons.ManualEdit;
            }
            else if (reasonElement.ValueKind != JsonValueKind.String ||
                     !StockEditReasons.TryMap(reasonElement.GetString(), out var mappedReason))
            {
                throw new DomainException("VALIDATION_ERROR");
            }
            else
            {
                stockReason = mappedReason;
            }
        }

        var nextStock = currentStock;
        if (request.Payload.TryGetProperty("stock_millis", out var stockElement))
        {
            if (stockElement.ValueKind != JsonValueKind.Number || !stockElement.TryGetInt64(out nextStock) || nextStock < 0)
            {
                throw new DomainException("VALIDATION_ERROR");
            }
        }

        // M-028 §3: on edit the same identity rule applies — name + type + colour + custom-field
        // values — so a variant may exist but two identical products may not.
        var effectiveFields = operatorFields ?? transaction.GetProductOperatorFields(request.StoreId, productId);
        var identity = ProductIdentity.Key(name, category, color, effectiveFields);
        var identityConflict = transaction.GetProducts().FirstOrDefault(product =>
            product.StoreId == request.StoreId && product.IsActive && product.ProductId != productId &&
            ProductIdentity.Key(
                product.Name,
                product.Category,
                product.Color,
                transaction.GetProductOperatorFields(request.StoreId, product.ProductId)) == identity);
        if (identityConflict is not null)
        {
            return Rejected("PRODUCT_NAME_CONFLICT", new
            {
                conflicting_product_id = identityConflict.ProductId,
                product = ProductProjection(identityConflict)
            });
        }

        if (!string.IsNullOrWhiteSpace(barcode) &&
            transaction.GetProducts().Any(product =>
                product.StoreId == request.StoreId && product.IsActive && product.ProductId != productId &&
                string.Equals((product.Barcode ?? string.Empty).Trim(), barcode, StringComparison.OrdinalIgnoreCase)))
        {
            return Rejected("DUPLICATE_BARCODE");
        }

        var updated = current with
        {
            Name = name,
            NormalizedName = normalizedName,
            SimilarityKey = similarityKey,
            UnitPriceRials = price,
            PurchasePriceRials = purchasePrice,
            Specification = specification,
            Category = category,
            Color = color,
            Barcode = barcode,
            GroupId = groupId,
            Version = checked(current.Version + 1)
        };
        transaction.SaveProduct(updated);
        if (operatorFields is not null)
        {
            transaction.SaveProductOperatorFields(request.StoreId, productId, operatorFields);
        }

        var delta = checked(nextStock - currentStock);
        if (delta != 0)
        {
            transaction.AppendInventory(new InventoryEvent(
                Guid.NewGuid(), request.StoreId, productId, delta, InventoryEventType.Adjustment,
                request.OperationId, request.DeviceId, Reason: stockReason));
        }

        return Accepted(new
        {
            product = ProductProjection(updated),
            version = updated.Version,
            stock_millis = nextStock,
            operator_fields = operatorFields ?? transaction.GetProductOperatorFields(request.StoreId, productId)
        });
    }

    private string CreateDraft(OperationRequest request, IHubTransaction transaction)
    {
        // M-021 §2.1: an explicit customer_phone_declined=true flag creates the draft with NO
        // customer number. A missing number WITHOUT the flag stays a validation error.
        var declined = request.Payload.TryGetProperty("customer_phone_declined", out var declinedElement) &&
            declinedElement.ValueKind == JsonValueKind.True;
        if (declined &&
            request.Payload.TryGetProperty("customer_phone", out var conflicting) &&
            conflicting.ValueKind == JsonValueKind.String &&
            !string.IsNullOrWhiteSpace(conflicting.GetString()))
        {
            return Rejected("VALIDATION_ERROR");
        }

        string? externalInvoiceNumber = null;
        if (request.Payload.TryGetProperty("external_invoice_number", out _))
        {
            externalInvoiceNumber = RequiredString(request.Payload, "external_invoice_number");
        }

        var invoiceId = Guid.NewGuid();
        var lockId = Guid.NewGuid();
        // Acquire before any write: a conflict must not leave a second draft in the rejected transaction.
        // A declined draft locks per DRAFT (its synthetic key is unique per lock), never per customer number.
        var draftLock = _locks.Acquire(
            request.StoreId,
            declined
                ? SyntheticDraftPhone(lockId)
                : PhoneNormalizer.Normalize(RequiredString(request.Payload, "customer_phone")),
            invoiceId, request.DeviceId, lockId, 300);
        var invoice = new Invoice(invoiceId, request.StoreId, request.OperationId, request.DeviceId, _clock.UtcNow,
            externalInvoiceNumber, customerPhoneDeclined: declined);
        transaction.SaveInvoice(invoice);
        transaction.SaveDraftLock(draftLock);
        return Accepted(new
        {
            invoice = InvoiceProjection(invoice),
            @lock = LockProjection(draftLock, declined),
            next_display_number = checked(transaction.GetDisplayNumberHighWatermark(request.StoreId) + 1)
        });
    }

    /// <summary>
    /// M-021 §2.1: the per-draft lock key for a phone-declined draft. The key is
    /// '+' plus decimal digits only, so every DraftLockManager path that re-normalizes
    /// it (accept-change, release, persistence restore) keeps it byte-identical, and
    /// it is unique per lock ID, so the per-store active-lock unique index is never
    /// contended by two phone-declined drafts.
    /// </summary>
    private static string SyntheticDraftPhone(Guid lockId)
    {
        var digits = new BigInteger(lockId.ToByteArray().Concat(new byte[] { 0 }).ToArray())
            .ToString(CultureInfo.InvariantCulture);
        return "+" + digits.PadLeft(3, '0');
    }

    private string AddItem(OperationRequest request, IHubTransaction transaction)
    {
        var invoiceId = RequiredGuid(request.Payload, "invoice_id");
        var invoice = transaction.GetInvoice(request.StoreId, invoiceId)
            ?? throw new DomainException("INVOICE_NOT_FOUND");
        var draftLock = RequireOwnedLock(request, invoiceId);
        var description = RequiredString(request.Payload, "description");
        var quantity = RequiredInt64(request.Payload, "quantity_millis");
        var unitPrice = RequiredInt64(request.Payload, "unit_price_rials");
        var lineTotal = RequiredInt64(request.Payload, "line_total_rials");
        if (quantity <= 0 || unitPrice < 0 || lineTotal < 0)
        {
            throw new DomainException("VALIDATION_ERROR");
        }

        var expectedTotal = checked(quantity * unitPrice);
        if (expectedTotal % 1000 != 0 || lineTotal != expectedTotal / 1000)
        {
            throw new DomainException("VALIDATION_ERROR");
        }

        string? productId = null;
        Product? pricedProduct = null;
        if (request.Payload.TryGetProperty("product_id", out _))
        {
            productId = RequiredString(request.Payload, "product_id");
            var product = transaction.GetProduct(request.StoreId, productId);
            if (product is null || !product.IsActive)
            {
                throw new DomainException("PRODUCT_NOT_FOUND");
            }

            pricedProduct = product;
        }

        // M-020 item 2: a line that names a product may deviate from the product price
        // only at OPERATOR level or above; a SELLER's deviating line is rejected 403.
        if (pricedProduct is not null && unitPrice != pricedProduct.UnitPriceRials &&
            !HubLevelGuard.AtLeast(DeviceLevel(request.StoreId, request.DeviceId), HubOperatorLevel.Operator))
        {
            throw new DomainException("INSUFFICIENT_LEVEL");
        }

        invoice.AddItem(new InvoiceItem(
            Guid.NewGuid(), request.StoreId, invoice.Items.Count + 1, description,
            quantity, unitPrice, lineTotal, productId));
        if (!_locks.AcceptChange(request.StoreId, draftLock.CustomerPhone, request.DeviceId, DraftChangeKind.Item))
        {
            throw new DomainException("LOCK_NOT_OWNED");
        }

        transaction.SaveInvoice(invoice);
        transaction.SaveDraftLock(draftLock);
        return Accepted(new { invoice = InvoiceProjection(invoice), @lock = LockProjection(draftLock, invoice.CustomerPhoneDeclined) });
    }

    private string Issue(OperationRequest request, IHubTransaction transaction)
    {
        var invoiceId = RequiredGuid(request.Payload, "invoice_id");
        var invoice = transaction.GetInvoice(request.StoreId, invoiceId)
            ?? throw new DomainException("INVOICE_NOT_FOUND");
        var draftLock = RequireOwnedLock(request, invoiceId);
        try
        {
            invoice.EnsureIssuable();
        }
        catch (InvalidOperationException)
        {
            throw new DomainException("INVOICE_NOT_ISSUABLE");
        }

        // v1.1 emission is gated on the Cloud advertising v1.1
        // (HubReplicationOptions.PayloadV11Enabled). Invalid v1.1 field values
        // are rejected here (400 VALIDATION_ERROR) before any state is mutated,
        // per addendum section 5; recorded values are echoed back absent-omitted.
        InvoiceV11? v11 = null;
        if (_replicationOptions.PayloadV11Enabled)
        {
            v11 = ReadV11(request.Payload, request.StoreId);
        }

        var next = checked(transaction.GetDisplayNumberHighWatermark(request.StoreId) + 1);
        var snapshot = HubJson.Element(new { invoice_id = invoiceId, display_number = next });
        var payload = CanonicalJson.Serialize(snapshot);
        var digest = CanonicalJson.Sha256Hex(snapshot);
        invoice.Issue(next, _clock.UtcNow, payload, digest);
        if (!_locks.Release(request.StoreId, draftLock.CustomerPhone, request.DeviceId, LockReleaseReason.Issue))
        {
            throw new DomainException("LOCK_NOT_OWNED");
        }

        // C-98 / DoD-A point 3: the demo SMS line. It runs inside the same domain callback
        // (so it can never observe a committed invoice that later rolls back) and it is
        // wrapped because a demo-only side effect must never fail a real sale: the shop
        // owner keeps a valid invoice even if the outbox file cannot be written.
        // M-021 §2.1: a phone-declined invoice always reports NO_CUSTOMER_PHONE — the
        // existing branch is now reachable because the draft really has no number.
        var smsStatus = SendDemoSmsLine(
            request.StoreId, invoice.CustomerPhoneDeclined ? null : draftLock.CustomerPhone, next);
        invoice.SetSmsStatus(smsStatus);

        transaction.SaveInvoice(invoice);
        transaction.SaveDraftLock(draftLock);
        transaction.SetDisplayNumberHighWatermark(request.StoreId, next);

        return Accepted(new
        {
            invoice = v11 is not null ? (object)InvoiceProjectionV11(invoice, v11) : InvoiceProjection(invoice),
            @lock = LockProjection(draftLock, invoice.CustomerPhoneDeclined),
            next_display_number = checked(next + 1),
            demo_sms = smsStatus
        });
    }

    /// <summary>Writes the demo SMS line for an issued invoice and reports what happened.</summary>
    private string SendDemoSmsLine(Guid storeId, string? customerPhone, long displayNumber)
    {
        if (string.IsNullOrWhiteSpace(customerPhone))
        {
            return "NO_CUSTOMER_PHONE";
        }

        try
        {
            _store.SendDemoSms(storeId, customerPhone, DemoSmsBody(displayNumber), displayNumber);
            return "WRITTEN";
        }
        catch (Exception)
        {
            // Demo-only side effect. Never let it change the outcome of a real issue.
            return "WRITE_FAILED";
        }
    }

    /// <summary>Demo SMS text. No legal claims and no real invoice data (PM-06/PM-17).</summary>
    private static string DemoSmsBody(long displayNumber) =>
        $"فاکتور دیجیتال کندو صادر شد. شمارهٔ فاکتور: {displayNumber}";

    private string Cancel(OperationRequest request, IHubTransaction transaction)
    {
        var invoiceId = RequiredGuid(request.Payload, "invoice_id");
        var invoice = transaction.GetInvoice(request.StoreId, invoiceId)
            ?? throw new DomainException("INVOICE_NOT_FOUND");
        var draftLock = RequireOwnedLock(request, invoiceId);
        invoice.Retire(_clock.UtcNow, RetirementReason.Cancel);
        if (!_locks.Release(request.StoreId, draftLock.CustomerPhone, request.DeviceId, LockReleaseReason.Cancel))
        {
            throw new DomainException("LOCK_NOT_OWNED");
        }

        transaction.SaveInvoice(invoice);
        transaction.SaveDraftLock(draftLock);
        return Accepted(new { invoice = InvoiceProjection(invoice), @lock = LockProjection(draftLock, invoice.CustomerPhoneDeclined) });
    }

    private string RevokeInvoice(OperationRequest request, IHubTransaction transaction)
    {
        var invoiceId = RequiredGuid(request.Payload, "invoice_id");
        var reason = RequiredString(request.Payload, "reason").Trim();
        if (reason.Length > 500)
        {
            throw new DomainException("VALIDATION_ERROR");
        }

        var invoice = transaction.GetInvoice(request.StoreId, invoiceId)
            ?? throw new DomainException("INVOICE_NOT_FOUND");
        if (invoice.Status == InvoiceStatus.Revoked)
        {
            throw new DomainException("INVOICE_ALREADY_REVOKED");
        }

        try
        {
            invoice.Revoke(reason, request.DeviceId, request.OperationId, _clock.UtcNow);
        }
        catch (InvalidOperationException)
        {
            throw new DomainException("INVOICE_NOT_ISSUED");
        }
        catch (ArgumentException)
        {
            throw new DomainException("VALIDATION_ERROR");
        }

        transaction.SaveInvoice(invoice);
        return Accepted(new
        {
            invoice = new
            {
                invoice_id = invoice.InvoiceId,
                status = "REVOKED",
                revoked_at = invoice.RevokedAt,
                revocation_reason = invoice.RevocationReason,
                revoked_by_device_id = invoice.RevokedByDeviceId,
                revocation_operation_id = invoice.RevocationOperationId
            },
            financial_effects = new
            {
                refund = "NOT_PERFORMED",
                inventory_return = "NOT_PERFORMED"
            }
        });
    }

    private DraftLock RequireOwnedLock(OperationRequest request, Guid invoiceId)
    {
        // PrepareTimeout runs before the SQLite transaction. Do not open a nested
        // store transaction here; an expired lock is simply not owned.
        var current = _locks.GetByInvoice(request.StoreId, invoiceId);
        if (current is null || current.State != DraftLockState.Active || current.DeviceId != request.DeviceId)
        {
            throw new DomainException("LOCK_NOT_OWNED");
        }

        return current;
    }

    private void PrepareTimeout(OperationRequest request)
    {
        if (request.OperationType == "invoice.draft_create" &&
            request.Payload.TryGetProperty("customer_phone", out var phone) &&
            phone.ValueKind == JsonValueKind.String)
        {
            PersistTimeout(_locks.Get(request.StoreId, phone.GetString()!));
        }
        else if (request.OperationType.StartsWith("invoice.", StringComparison.Ordinal) &&
                 request.Payload.TryGetProperty("invoice_id", out var invoice) &&
                 invoice.ValueKind == JsonValueKind.String &&
                 Guid.TryParse(invoice.GetString(), out var invoiceId))
        {
            PersistTimeout(_locks.GetByInvoice(request.StoreId, invoiceId));
        }
    }

    private void PersistTimeout(DraftLock? current)
    {
        if (current?.State == DraftLockState.Released && current.ReleaseReason == LockReleaseReason.Timeout)
        {
            _store.CompleteTimeout(current);
        }
    }

    private void ReloadLocks() => _locks.ReplaceForPersistence(_store.GetDraftLocks());

    private static HubOperationResult? ValidateEnvelope(
        Guid routeStoreId,
        HubSession session,
        HubOperationRequest request)
    {
        string? code = null;
        if (request.ProtocolVersion != "0" || request.SessionId != session.SessionId ||
            request.StoreId != routeStoreId || request.StoreId != session.StoreId ||
            request.DeviceId != session.DeviceId || string.IsNullOrWhiteSpace(request.OperationId) ||
            string.IsNullOrWhiteSpace(request.OperationType) || request.Payload.ValueKind != JsonValueKind.Object)
        {
            code = "VALIDATION_ERROR";
        }

        OperationRequest? domain = null;
        if (code is null)
        {
            domain = new OperationRequest(
                request.StoreId!.Value, request.DeviceId!.Value, request.OperationId!,
                request.OperationType!, request.BaseVersion, request.Payload);
            if (request.RequestHash is null ||
                !string.Equals(request.RequestHash, domain.RequestHash, StringComparison.Ordinal))
            {
                code = "REQUEST_HASH_MISMATCH";
            }
        }

        return code is null
            ? null
            : new HubOperationResult(400, new HubOperationReply(
                code, "REJECTED", null, request.RequestHash, false, Empty()));
    }

    private static string Accepted(object response) => Stored("SUCCEEDED", "ACCEPTED", response);
    private static string Rejected(string status) => Stored(status, "REJECTED", new { });
    private static string Rejected(string status, object response) => Stored(status, "REJECTED", response);

    private static string Stored(string status, string resultStatus, object response) =>
        JsonSerializer.Serialize(new StoredOperationResponse(status, resultStatus, HubJson.Element(response)), HubJson.Options);

    private static int HttpStatus(string status) => status switch
    {
        "SUCCEEDED" => 200,
        "PRODUCT_NOT_FOUND" or "INVOICE_NOT_FOUND" => 404,
        "VERSION_CONFLICT" or "PRODUCT_NAME_CONFLICT" or "DRAFT_LOCK_CONFLICT" or "DRAFT_ALREADY_ACTIVE" or
            "LOCK_NOT_OWNED" or "INVOICE_NOT_ISSUABLE" or "INVOICE_NOT_ISSUED" or "INVOICE_ALREADY_REVOKED" or
            "UNKNOWN_GROUP" or "DUPLICATE_BARCODE" => 409,
        "INSUFFICIENT_LEVEL" => 403,
        _ => 400
    };

    /// <summary>M-020 item 1: the effective level of the device that submitted the operation.</summary>
    private string DeviceLevel(Guid storeId, Guid deviceId) =>
        HubLevelGuard.EffectiveLevel(_access.GetDevices(storeId)
            .FirstOrDefault(device => device.DeviceId == deviceId));

    private static object ProductProjection(Product product) => new
    {
        store_id = product.StoreId,
        product_id = product.ProductId,
        name = product.Name,
        normalized_name = product.NormalizedName,
        similarity_key = product.SimilarityKey,
        unit_price_rials = product.UnitPriceRials,
        purchase_price_rials = product.PurchasePriceRials,
        profit_rials = product.ProfitRials,
        version = product.Version,
        is_active = product.IsActive,
        specification = product.Specification,
        product_tag_number = product.ProductTagNumber,
        type = product.Category,
        category = product.Category,
        color = product.Color,
        size = product.Size,
        material = product.Material,
        brand = product.Brand,
        barcode = product.Barcode,
        group_id = product.GroupId
    };

    private static object InvoiceProjection(Invoice invoice) => new
    {
        invoice_id = invoice.InvoiceId,
        external_invoice_number = invoice.ExternalInvoiceNumber,
        display_number = invoice.DisplayNumber,
        status = invoice.Status.ToString().ToUpperInvariant(),
        retired = invoice.RetiredAt is not null,
        retirement_reason = invoice.RetirementReason?.ToString().ToUpperInvariant(),
        issued_at = invoice.IssuedAt,
        issued_payload = IssuedPayloadProjection(invoice),
        issued_content_sha256 = invoice.IssuedContentSha256,
        customer_phone_declined = invoice.CustomerPhoneDeclined,
        sms_status = invoice.SmsStatus,
        items = invoice.Items.Select(item => new
        {
            invoice_item_id = item.InvoiceItemId,
            line_number = item.LineNumber,
            description = item.Description,
            quantity_millis = item.QuantityMillis,
            unit_price_rials = item.UnitPriceRials,
            line_total_rials = item.LineTotalRials,
            product_id = item.ProductId
        }).ToArray()
    };

    private static JsonElement? IssuedPayloadProjection(Invoice invoice)
    {
        if (invoice.IssuedPayload is null)
        {
            return null;
        }

        using var document = JsonDocument.Parse(invoice.IssuedPayload);
        return document.RootElement.Clone();
    }

    private static readonly HashSet<string> V11PaymentTypes = new(StringComparer.Ordinal)
    {
        "card-reader", "card-to-card", "cash", "credit"
    };

    private sealed record InvoiceV11(string? CustomerName, List<HubReplicationPaymentV11>? Payments, string? CurrencyUnit, long? RemainingBalance);

    /// <summary>Builds response_snapshot.response.invoice for a v1.1 issuance.</summary>
    /// <remarks>
    /// The explicit marker invoice_schema_version = "1.1" is always stamped when
    /// emitting v1.1 (addendum section 4.1). The four optional fields are
    /// recorded values only, echoed back as delivered by the store, and omitted
    /// when absent (addendum sections 2.3 and 3.3).
    /// </remarks>
    private static JsonElement InvoiceProjectionV11(Invoice invoice, InvoiceV11 v11)
    {
        var issuedPayload = IssuedPayloadProjection(invoice);
        var items = invoice.Items.Select(item => new Dictionary<string, object?>
        {
            ["invoice_item_id"] = item.InvoiceItemId,
            ["line_number"] = item.LineNumber,
            ["description"] = item.Description,
            ["quantity_millis"] = item.QuantityMillis,
            ["unit_price_rials"] = item.UnitPriceRials,
            ["line_total_rials"] = item.LineTotalRials,
        }).ToArray();

        for (var index = 0; index < items.Length; index++)
        {
            if (invoice.Items[index].ProductId is string productId)
            {
                items[index]["product_id"] = productId;
            }
        }

        var dict = new Dictionary<string, object?>
        {
            ["invoice_id"] = invoice.InvoiceId,
            ["external_invoice_number"] = invoice.ExternalInvoiceNumber,
            ["display_number"] = invoice.DisplayNumber,
            ["status"] = invoice.Status.ToString().ToUpperInvariant(),
            ["retired"] = invoice.RetiredAt is not null,
        };

        if (invoice.RetirementReason is RetirementReason retirementReason)
        {
            dict["retirement_reason"] = retirementReason.ToString().ToUpperInvariant();
        }

        if (invoice.IssuedAt is DateTimeOffset issuedAt)
        {
            dict["issued_at"] = issuedAt;
        }

        if (issuedPayload is not null)
        {
            dict["issued_payload"] = issuedPayload;
        }

        if (invoice.IssuedContentSha256 is not null)
        {
            dict["issued_content_sha256"] = invoice.IssuedContentSha256;
        }

        dict["items"] = items;
        dict["invoice_schema_version"] = "1.1";

        if (v11.CustomerName is not null)
        {
            dict["customer_name"] = v11.CustomerName;
        }

        if (v11.Payments is not null)
        {
            dict["payments"] = v11.Payments;
        }

        if (v11.CurrencyUnit is not null)
        {
            dict["currency_unit"] = v11.CurrencyUnit;
        }

        if (v11.RemainingBalance is long remainingBalance)
        {
            dict["remaining_balance"] = remainingBalance;
        }

        var json = JsonSerializer.Serialize(dict, HubJson.Options);
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    private InvoiceV11 ReadV11(JsonElement payload, Guid storeId)
    {
        string? customerName = null;
        List<HubReplicationPaymentV11>? payments = null;
        long? remainingBalance = null;

        if (payload.TryGetProperty("customer_name", out var customerNameElement) &&
            customerNameElement.ValueKind != JsonValueKind.Null)
        {
            if (customerNameElement.ValueKind != JsonValueKind.String)
            {
                throw new DomainException("VALIDATION_ERROR");
            }

            var name = customerNameElement.GetString() ?? string.Empty;
            if (name.Length < 1 || name.Length > 255)
            {
                throw new DomainException("VALIDATION_ERROR");
            }

            customerName = name;
        }

        if (payload.TryGetProperty("payments", out var paymentsElement) &&
            paymentsElement.ValueKind != JsonValueKind.Null)
        {
            if (paymentsElement.ValueKind != JsonValueKind.Array)
            {
                throw new DomainException("VALIDATION_ERROR");
            }

            payments = new List<HubReplicationPaymentV11>();
            foreach (var payment in paymentsElement.EnumerateArray())
            {
                payments.Add(ReadV11Payment(payment));
            }
        }

        if (payload.TryGetProperty("remaining_balance", out var remainingElement) &&
            remainingElement.ValueKind != JsonValueKind.Null)
        {
            if (remainingElement.ValueKind != JsonValueKind.Number ||
                !remainingElement.TryGetInt64(out var amount))
            {
                throw new DomainException("VALIDATION_ERROR");
            }

            remainingBalance = amount;
        }

        string? currencyUnit = null;
        if (_replicationOptions.PayloadV11StoreCurrencies is not null &&
            _replicationOptions.PayloadV11StoreCurrencies.TryGetValue(storeId, out var configured) &&
            configured is not null)
        {
            if (configured is not "rial" and not "toman")
            {
                throw new DomainException("VALIDATION_ERROR");
            }

            currencyUnit = configured;
        }

        return new InvoiceV11(customerName, payments, currencyUnit, remainingBalance);
    }

    private static HubReplicationPaymentV11 ReadV11Payment(JsonElement payment)
    {
        if (payment.ValueKind != JsonValueKind.Object ||
            !payment.TryGetProperty("type", out var type) || type.ValueKind != JsonValueKind.String ||
            !V11PaymentTypes.Contains(type.GetString() ?? string.Empty) ||
            !payment.TryGetProperty("amount", out var amount) || amount.ValueKind != JsonValueKind.Number ||
            !amount.TryGetInt64(out var value))
        {
            throw new DomainException("VALIDATION_ERROR");
        }

        return new HubReplicationPaymentV11(type.GetString()!, value);
    }

    private static object LockProjection(DraftLock draftLock, bool customerPhoneDeclined) => new
    {
        lock_id = draftLock.LockId,
        store_id = draftLock.StoreId,
        // M-021 §2.1: a declined draft carries no customer number; its internal per-draft
        // lock key is never exposed as a phone.
        customer_phone = customerPhoneDeclined ? null : draftLock.CustomerPhone,
        customer_phone_declined = customerPhoneDeclined,
        invoice_id = draftLock.InvoiceId,
        device_id = draftLock.DeviceId,
        acquired_at = draftLock.AcquiredAt,
        last_activity_at = draftLock.LastActivityAt,
        timeout_seconds = draftLock.TimeoutSeconds,
        expires_at = draftLock.ExpiresAt,
        state = draftLock.State.ToString().ToUpperInvariant(),
        release_reason = draftLock.ReleaseReason?.ToString().ToUpperInvariant()
    };

    private static string? OptionalString(JsonElement payload, string name)
    {
        var value = payload.GetProperty(name);
        if (value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            throw new DomainException("VALIDATION_ERROR");
        }

        var text = value.GetString();
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }

    private static string RequiredString(JsonElement payload, string name)
    {
        if (!payload.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(value.GetString()))
        {
            throw new DomainException("VALIDATION_ERROR");
        }

        return value.GetString()!;
    }

    private static Guid RequiredGuid(JsonElement payload, string name) =>
        Guid.TryParse(RequiredString(payload, name), out var value)
            ? value
            : throw new DomainException("VALIDATION_ERROR");

    private static long RequiredInt64(JsonElement payload, string name)
    {
        if (!payload.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Number ||
            !value.TryGetInt64(out var number))
        {
            throw new DomainException("VALIDATION_ERROR");
        }

        return number;
    }

    private static JsonElement Empty() => HubJson.Element(new { });

    private sealed class DomainException(string code) : Exception
    {
        public string Code { get; } = code;
    }
}
