using System.Net;
using Kandoo.Core;
using Xunit;

namespace Kandoo.Hub.Tests;

public sealed class ApiFirstInvoiceTests : IDisposable
{
    private readonly HubApiFactory _factory = new();
    private readonly HubApiClient _api;

    public ApiFirstInvoiceTests() => _api = new HubApiClient(_factory);

    [Fact]
    public async Task C23_SaleDraftItemIssueAndOptionalPrintReplayThroughNativeOperations()
    {
        var storeId = Guid.NewGuid();
        var owner = await _api.Owner(storeId, Guid.NewGuid(), Guid.NewGuid());
        var paired = await _api.Pair(owner, storeId, Guid.NewGuid());

        var serviceTypes = await _api.Get($"/v1/stores/{storeId:D}/service-types", paired.Session.Token);
        Assert.Equal(HttpStatusCode.OK, serviceTypes.StatusCode);
        var types = serviceTypes.Body.GetProperty("items").EnumerateArray().ToArray();
        Assert.Equal(3, types.Length);
        Assert.True(types.Single(value => value.GetProperty("service_type").GetString() == "SALE").GetProperty("enabled").GetBoolean());
        Assert.False(types.Single(value => value.GetProperty("service_type").GetString() == "RENTAL").GetProperty("enabled").GetBoolean());
        Assert.False(types.Single(value => value.GetProperty("service_type").GetString() == "OTHER").GetProperty("enabled").GetBoolean());

        var operationCount = _factory.Store.LoadOperationLog().Count(storeId);
        foreach (var disabledType in new[] { "RENTAL", "OTHER" })
        {
            var disabled = await _api.Post($"/v1/stores/{storeId:D}/invoices/drafts", new
            {
                operation_id = $"disabled-{disabledType}",
                service_type = disabledType,
                customer_phone = "+989120000101"
            }, paired.Session.Token);
            Assert.Equal(HttpStatusCode.NotImplemented, disabled.StatusCode);
            Assert.Equal("SERVICE_TYPE_DISABLED", disabled.Body.GetProperty("code").GetString());
        }

        Assert.Equal(operationCount, _factory.Store.LoadOperationLog().Count(storeId));
        var draftBody = new
        {
            operation_id = "c23-draft-1",
            service_type = "SALE",
            customer_phone = "+989120000101",
            external_invoice_number = "native-c23-1"
        };
        var draft = await _api.Post($"/v1/stores/{storeId:D}/invoices/drafts", draftBody, paired.Session.Token);
        Assert.Equal(HttpStatusCode.OK, draft.StatusCode);
        Assert.Equal("SUCCEEDED", draft.Body.GetProperty("status").GetString());
        Assert.Equal("IRR", draft.Body.GetProperty("currency").GetProperty("code").GetString());
        var invoiceId = draft.Body.GetProperty("response").GetProperty("invoice").GetProperty("invoice_id").GetGuid();
        var draftReplay = await _api.Post($"/v1/stores/{storeId:D}/invoices/drafts", draftBody, paired.Session.Token);
        Assert.True(draftReplay.Body.GetProperty("idempotent_replay").GetBoolean());
        Assert.Equal(invoiceId, draftReplay.Body.GetProperty("response").GetProperty("invoice").GetProperty("invoice_id").GetGuid());

        var item = await _api.Post($"/v1/stores/{storeId:D}/invoices/{invoiceId:D}/items", new
        {
            operation_id = "c23-item-1",
            service_type = "SALE",
            description = "Two units",
            quantity_millis = 2_000,
            unit_price_rials = 1_500
        }, paired.Session.Token);
        Assert.Equal(HttpStatusCode.OK, item.StatusCode);
        Assert.Equal(3_000, item.Body.GetProperty("response").GetProperty("invoice").GetProperty("items")[0]
            .GetProperty("line_total_rials").GetInt64());

        var issueBody = new { operation_id = "c23-issue-1", service_type = "SALE", print = true };
        var issued = await _api.Post($"/v1/stores/{storeId:D}/invoices/{invoiceId:D}/issue", issueBody, paired.Session.Token);
        Assert.Equal(HttpStatusCode.OK, issued.StatusCode);
        Assert.Equal("SUCCEEDED", issued.Body.GetProperty("status").GetString());
        Assert.Equal(1, issued.Body.GetProperty("response").GetProperty("invoice").GetProperty("display_number").GetInt64());
        Assert.True(issued.Body.GetProperty("print").GetProperty("requested").GetBoolean());
        Assert.Equal("PRINT_ADAPTER_DISABLED", issued.Body.GetProperty("print").GetProperty("status").GetString());
        Assert.Equal(
            "src/Kandoo.Core/Invoice.cs:InvoiceItem.UnitPriceRials/LineTotalRials",
            issued.Body.GetProperty("currency").GetProperty("invoice_source").GetString());
        var issueReplay = await _api.Post($"/v1/stores/{storeId:D}/invoices/{invoiceId:D}/issue", issueBody, paired.Session.Token);
        Assert.True(issueReplay.Body.GetProperty("idempotent_replay").GetBoolean());
        Assert.Equal(1, issueReplay.Body.GetProperty("response").GetProperty("invoice").GetProperty("display_number").GetInt64());

        var secondDraft = await _api.Post($"/v1/stores/{storeId:D}/invoices/drafts", new
        {
            operation_id = "c23-draft-2",
            service_type = "SALE",
            customer_phone = "+989120000101"
        }, paired.Session.Token);
        var secondInvoiceId = secondDraft.Body.GetProperty("response").GetProperty("invoice").GetProperty("invoice_id").GetGuid();
        var secondItem = await _api.Post($"/v1/stores/{storeId:D}/invoices/{secondInvoiceId:D}/items", new
        {
            operation_id = "c23-item-2",
            service_type = "SALE",
            description = "One unit",
            quantity_millis = 1_000,
            unit_price_rials = 2_000
        }, paired.Session.Token);
        Assert.Equal(HttpStatusCode.OK, secondItem.StatusCode);
        var secondIssue = await _api.Post($"/v1/stores/{storeId:D}/invoices/{secondInvoiceId:D}/issue", new
        {
            operation_id = "c23-issue-2",
            service_type = "SALE"
        }, paired.Session.Token);
        Assert.Equal(HttpStatusCode.OK, secondIssue.StatusCode);
        Assert.False(secondIssue.Body.GetProperty("print").GetProperty("requested").GetBoolean());
        Assert.Equal("NOT_REQUESTED", secondIssue.Body.GetProperty("print").GetProperty("status").GetString());
        Assert.Equal(2, secondIssue.Body.GetProperty("response").GetProperty("invoice").GetProperty("display_number").GetInt64());
    }

    [Fact]
    public async Task InvoiceRevocationIsAuditedIdempotentAndDoesNotTouchIssuedContentOrStock()
    {
        var storeId = Guid.NewGuid();
        var owner = await _api.Owner(storeId, Guid.NewGuid(), Guid.NewGuid());
        var managerGrant = await _api.IssueGrant(owner, storeId, level: HubOperatorLevel.Manager);
        Assert.Equal(HttpStatusCode.OK, managerGrant.StatusCode);
        var managerQr = managerGrant.Body.GetProperty("qr");
        var managerPairingId = managerQr.GetProperty("pairing_id").GetString()!;
        var managerNonce = managerQr.GetProperty("nonce").GetString()!;
        var managerDeviceId = Guid.NewGuid();
        var managerConsume = await _api.Consume(managerPairingId, managerNonce, managerDeviceId);
        Assert.Equal(HttpStatusCode.OK, managerConsume.StatusCode);
        var paired = new PairedDevice(
            new TestSession(
                managerConsume.Body.GetProperty("session_token").GetString()!,
                managerConsume.Body.GetProperty("session").GetProperty("session_id").GetString()!,
                managerDeviceId,
                null),
            managerConsume.Body.GetProperty("device_credential").GetString()!,
            managerPairingId,
            managerNonce,
            managerQr,
            managerConsume.Body);

        var draft = await _api.Post($"/v1/stores/{storeId:D}/invoices/drafts", new
        {
            operation_id = "revoke-draft-1",
            service_type = "SALE",
            customer_phone = "+989120000101"
        }, paired.Session.Token);
        var invoiceId = draft.Body.GetProperty("response").GetProperty("invoice").GetProperty("invoice_id").GetGuid();

        var item = await _api.Post($"/v1/stores/{storeId:D}/invoices/{invoiceId:D}/items", new
        {
            operation_id = "revoke-item-1",
            service_type = "SALE",
            description = "Original item",
            quantity_millis = 2_000,
            unit_price_rials = 1_500
        }, paired.Session.Token);
        Assert.Equal(HttpStatusCode.OK, item.StatusCode);

        var issued = await _api.Post($"/v1/stores/{storeId:D}/invoices/{invoiceId:D}/issue", new
        {
            operation_id = "revoke-issue-1",
            service_type = "SALE"
        }, paired.Session.Token);
        Assert.Equal(HttpStatusCode.OK, issued.StatusCode);
        var before = _factory.Store.GetInvoice(storeId, invoiceId)!;
        var issuedPayload = before.IssuedPayload;
        var issuedHash = before.IssuedContentSha256;
        var displayNumber = before.DisplayNumber;
        var items = before.Items.ToArray();
        var inventoryBefore = _factory.Store.GetInventoryEvents().Count;

        var revokeBody = new
        {
            operation_id = "revoke-issued-1",
            reason = "صدور اشتباه فاکتور"
        };
        var revoked = await _api.Post(
            $"/v1/stores/{storeId:D}/invoices/{invoiceId:D}/revoke",
            revokeBody,
            paired.Session.Token);
        Assert.Equal(HttpStatusCode.OK, revoked.StatusCode);
        Assert.Equal("SUCCEEDED", revoked.Body.GetProperty("status").GetString());
        var revokedInvoice = revoked.Body.GetProperty("response").GetProperty("invoice");
        Assert.Equal("REVOKED", revokedInvoice.GetProperty("status").GetString());
        Assert.Equal(revokeBody.reason, revokedInvoice.GetProperty("revocation_reason").GetString());
        Assert.Equal(paired.Session.DeviceId, revokedInvoice.GetProperty("revoked_by_device_id").GetGuid());
        Assert.Equal("NOT_PERFORMED", revoked.Body.GetProperty("response").GetProperty("financial_effects")
            .GetProperty("refund").GetString());
        Assert.Equal("NOT_PERFORMED", revoked.Body.GetProperty("response").GetProperty("financial_effects")
            .GetProperty("inventory_return").GetString());

        var persisted = _factory.Store.GetInvoice(storeId, invoiceId)!;
        Assert.Equal(InvoiceStatus.Revoked, persisted.Status);
        Assert.Equal(revokeBody.reason, persisted.RevocationReason);
        Assert.Equal(paired.Session.DeviceId, persisted.RevokedByDeviceId);
        Assert.Equal("revoke-issued-1", persisted.RevocationOperationId);
        Assert.NotNull(persisted.RevokedAt);
        Assert.Equal(issuedPayload, persisted.IssuedPayload);
        Assert.Equal(issuedHash, persisted.IssuedContentSha256);
        Assert.Equal(displayNumber, persisted.DisplayNumber);
        Assert.Equal(items, persisted.Items);
        var restoreProjection = HubInvoiceRestore.FromInvoice(persisted);
        var restoredInvoice = restoreProjection.ToInvoice(persisted.Items);
        Assert.Equal(InvoiceStatus.Revoked, restoredInvoice.Status);
        Assert.Equal(persisted.RevokedAt, restoredInvoice.RevokedAt);
        Assert.Equal(persisted.RevocationReason, restoredInvoice.RevocationReason);
        Assert.Equal(persisted.RevokedByDeviceId, restoredInvoice.RevokedByDeviceId);
        Assert.Equal(persisted.RevocationOperationId, restoredInvoice.RevocationOperationId);
        Assert.Equal(inventoryBefore, _factory.Store.GetInventoryEvents().Count);

        var operationCount = _factory.Store.LoadOperationLog().Count(storeId);
        var replay = await _api.Post(
            $"/v1/stores/{storeId:D}/invoices/{invoiceId:D}/revoke",
            revokeBody,
            paired.Session.Token);
        Assert.True(replay.Body.GetProperty("idempotent_replay").GetBoolean());
        Assert.Equal(operationCount, _factory.Store.LoadOperationLog().Count(storeId));

        var conflictingReplay = await _api.Post(
            $"/v1/stores/{storeId:D}/invoices/{invoiceId:D}/revoke",
            new { operation_id = "revoke-issued-1", reason = "دلیل متفاوت" },
            paired.Session.Token);
        Assert.Equal(HttpStatusCode.Conflict, conflictingReplay.StatusCode);
        Assert.Equal("OPERATION_ID_CONFLICT", conflictingReplay.Body.GetProperty("status").GetString());
        Assert.Equal(operationCount, _factory.Store.LoadOperationLog().Count(storeId));

        var duplicate = await _api.Post($"/v1/stores/{storeId:D}/invoices/{invoiceId:D}/revoke", new
        {
            operation_id = "revoke-issued-2",
            reason = "دلیل دوم"
        }, paired.Session.Token);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("INVOICE_ALREADY_REVOKED", duplicate.Body.GetProperty("status").GetString());
        // The rejected attempt is itself an immutable operation-log entry; invoice audit state is unchanged.
        Assert.Equal(operationCount + 1, _factory.Store.LoadOperationLog().Count(storeId));

        var wrongStore = await _api.Post($"/v1/stores/{Guid.NewGuid():D}/invoices/{invoiceId:D}/revoke", new
        {
            operation_id = "revoke-wrong-store",
            reason = "نباید انجام شود"
        }, paired.Session.Token);
        Assert.Equal(HttpStatusCode.Forbidden, wrongStore.StatusCode);
        Assert.Equal(InvoiceStatus.Revoked, _factory.Store.GetInvoice(storeId, invoiceId)!.Status);
    }

    [Fact]
    public async Task C23_ReviewApiIsFailClosedThenIssuesOnceWithOptionalPrint()
    {
        var storeId = Guid.NewGuid();
        var owner = await _api.Owner(storeId, Guid.NewGuid(), Guid.NewGuid());
        var paired = await _api.Pair(owner, storeId, Guid.NewGuid());
        var operationCount = _factory.Store.LoadOperationLog().Count(storeId);

        var accepted = await _api.Post($"/v1/stores/{storeId:D}/reviews", new
        {
            canonical_json = Golden()
        }, paired.Session.Token);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        Assert.Equal("REVIEW", accepted.Body.GetProperty("status").GetString());
        var reviewId = accepted.Body.GetProperty("review").GetProperty("review_id").GetString()!;
        var attention = await _api.Get($"/v1/stores/{storeId:D}/reviews/{reviewId}/attention", paired.Session.Token);
        Assert.Equal("OPERATOR_PHONE_REQUIRED", Assert.Single(attention.Body.GetProperty("items").EnumerateArray()).GetProperty("reason").GetString());

        var missingPhone = await _api.Post($"/v1/stores/{storeId:D}/reviews/{reviewId}/issue", new
        {
            service_type = "SALE"
        }, paired.Session.Token);
        Assert.Equal(HttpStatusCode.Conflict, missingPhone.StatusCode);
        Assert.Equal("OPERATOR_PHONE_REQUIRED", missingPhone.Body.GetProperty("status").GetString());
        var rental = await _api.Post($"/v1/stores/{storeId:D}/reviews/{reviewId}/issue", new
        {
            service_type = "RENTAL",
            print = true
        }, paired.Session.Token);
        Assert.Equal(HttpStatusCode.NotImplemented, rental.StatusCode);
        Assert.Equal(operationCount, _factory.Store.LoadOperationLog().Count(storeId));

        var phone = await _api.Post($"/v1/stores/{storeId:D}/reviews/{reviewId}/customer-phone", new
        {
            phone = "+98 912 000 0101"
        }, paired.Session.Token);
        Assert.Equal(HttpStatusCode.OK, phone.StatusCode);
        Assert.Equal("+989120000101", phone.Body.GetProperty("review").GetProperty("operator_phone").GetString());
        Assert.Equal(operationCount, _factory.Store.LoadOperationLog().Count(storeId));

        var issueBody = new { service_type = "SALE", print = true };
        var issued = await _api.Post($"/v1/stores/{storeId:D}/reviews/{reviewId}/issue", issueBody, paired.Session.Token);
        Assert.Equal(HttpStatusCode.OK, issued.StatusCode);
        Assert.Equal("ISSUED", issued.Body.GetProperty("status").GetString());
        Assert.Equal(1, issued.Body.GetProperty("display_number").GetInt64());
        Assert.Equal("PRINT_ADAPTER_DISABLED", issued.Body.GetProperty("print").GetProperty("status").GetString());
        var invoiceId = issued.Body.GetProperty("invoice_id").GetGuid();
        Assert.Equal(InvoiceStatus.Issued, _factory.Store.GetInvoice(storeId, invoiceId)!.Status);
        Assert.Equal(operationCount + 3, _factory.Store.LoadOperationLog().Count(storeId));

        var replay = await _api.Post($"/v1/stores/{storeId:D}/reviews/{reviewId}/issue", issueBody, paired.Session.Token);
        Assert.True(replay.Body.GetProperty("idempotent_replay").GetBoolean());
        Assert.Equal(invoiceId, replay.Body.GetProperty("invoice_id").GetGuid());
        Assert.Equal(operationCount + 3, _factory.Store.LoadOperationLog().Count(storeId));
    }

    [Fact]
    public async Task C23_SmsResendAndStatusAreIdempotentAndStoreScoped()
    {
        var storeId = Guid.NewGuid();
        var invoiceId = Guid.NewGuid();
        var owner = await _api.Owner(storeId, Guid.NewGuid(), Guid.NewGuid());
        var paired = await _api.Pair(owner, storeId, Guid.NewGuid());
        _factory.TestSms.Seed(storeId, invoiceId, "sms-original");
        var body = new { operation_id = "sms-resend-1", original_operation_id = "sms-original" };

        var resent = await _api.Post($"/v1/stores/{storeId:D}/invoices/{invoiceId:D}/sms/resend", body, paired.Session.Token);
        Assert.Equal(HttpStatusCode.OK, resent.StatusCode);
        Assert.Equal("SENT", resent.Body.GetProperty("status").GetString());
        Assert.Equal("stub-resend-1", resent.Body.GetProperty("provider_message_id").GetString());
        Assert.Equal(1, _factory.TestSms.CaptureCount);
        var replay = await _api.Post($"/v1/stores/{storeId:D}/invoices/{invoiceId:D}/sms/resend", body, paired.Session.Token);
        Assert.Equal("DUPLICATE", replay.Body.GetProperty("status").GetString());
        Assert.True(replay.Body.GetProperty("idempotent_replay").GetBoolean());
        Assert.Equal(1, _factory.TestSms.CaptureCount);

        var status = await _api.Get($"/v1/stores/{storeId:D}/invoices/{invoiceId:D}/sms/sms-resend-1", paired.Session.Token);
        Assert.Equal(HttpStatusCode.OK, status.StatusCode);
        Assert.Equal("SENT", status.Body.GetProperty("status").GetString());
        Assert.Equal(invoiceId, status.Body.GetProperty("invoice_id").GetGuid());
        var missing = await _api.Get($"/v1/stores/{storeId:D}/invoices/{Guid.NewGuid():D}/sms/sms-resend-1", paired.Session.Token);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        var wrongStore = await _api.Get($"/v1/stores/{Guid.NewGuid():D}/invoices/{invoiceId:D}/sms/sms-resend-1", paired.Session.Token);
        Assert.Equal(HttpStatusCode.Forbidden, wrongStore.StatusCode);
        Assert.Equal("STORE_ACCESS_DENIED", wrongStore.Body.GetProperty("code").GetString());
    }

    private static string Golden()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(
                directory.FullName, "tests", "Kandoo.Core.Tests", "Fixtures", "E11", "contracts", "goldens", "valid",
                "draft_mode_b_null_display_number.json");
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            directory = directory.Parent;
        }

        throw new FileNotFoundException("Could not locate the E-11 draft Mode-B golden.");
    }

    [Fact]
    public void ExistingPreRevocationDatabaseMigratesAuditColumnsWithoutResetOrDataLoss()
    {
        var directory = Path.Combine(Path.GetTempPath(), "kandoo-invoice-migration", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var databasePath = Path.Combine(directory, "legacy.db");
        var storeId = Guid.NewGuid();
        var invoiceId = Guid.NewGuid();
        try
        {
            using (var legacy = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={databasePath};Pooling=False"))
            {
                legacy.Open();
                using var command = legacy.CreateCommand();
                command.CommandText = """
                    CREATE TABLE invoices (
                        store_id TEXT NOT NULL,
                        invoice_id TEXT NOT NULL,
                        created_operation_id TEXT NOT NULL,
                        created_by_device_id TEXT NOT NULL,
                        created_at TEXT NOT NULL,
                        external_invoice_number TEXT NULL,
                        display_number INTEGER NULL,
                        status INTEGER NOT NULL,
                        retired_at TEXT NULL,
                        retirement_reason INTEGER NULL,
                        issued_at TEXT NULL,
                        issued_payload TEXT NULL,
                        issued_content_sha256 TEXT NULL,
                        customer_id TEXT NULL,
                        customer_phone_declined INTEGER NOT NULL DEFAULT 0,
                        sms_status TEXT NULL,
                        PRIMARY KEY (store_id, invoice_id)
                    );
                    INSERT INTO invoices (
                        store_id, invoice_id, created_operation_id, created_by_device_id,
                        created_at, external_invoice_number, display_number, status,
                        issued_at, issued_payload, issued_content_sha256,
                        customer_phone_declined, sms_status
                    ) VALUES (
                        $store, $invoice, 'legacy-create', $device,
                        '2026-01-01T00:00:00.0000000+00:00', 'legacy-number', 17, 3,
                        '2026-01-01T00:01:00.0000000+00:00', '{"legacy":true}', 'legacy-sha256', 0, NULL
                    );
                    """;
                command.Parameters.AddWithValue("$store", storeId.ToString("D"));
                command.Parameters.AddWithValue("$invoice", invoiceId.ToString("D"));
                command.Parameters.AddWithValue("$device", Guid.NewGuid().ToString("D"));
                command.ExecuteNonQuery();
            }

            using var migrated = new SqliteHubStore($"Data Source={databasePath};Pooling=False");
            var invoice = migrated.GetInvoice(storeId, invoiceId);
            Assert.NotNull(invoice);
            Assert.Equal("legacy-create", invoice!.CreatedOperationId);
            Assert.Equal("legacy-number", invoice.ExternalInvoiceNumber);
            Assert.Equal(InvoiceStatus.Issued, invoice.Status);
            Assert.Equal(17, invoice.DisplayNumber);
            Assert.Equal("legacy-sha256", invoice.IssuedContentSha256);
            Assert.Equal("{\"legacy\":true}", invoice.IssuedPayload);
            Assert.Null(invoice.RevokedAt);
            Assert.Null(invoice.RevocationReason);
            Assert.Null(invoice.RevokedByDeviceId);
            Assert.Null(invoice.RevocationOperationId);

            // The migration is part of the transaction boundary. Commit an unrelated,
            // legitimate store write before inspecting the schema; issued invoice content is immutable.
            migrated.SaveProduct(new Product(storeId, "migration-probe", "Migration probe", "migration-probe", "test", 100, 1));

            using var verify = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={databasePath};Pooling=False");
            verify.Open();
            using var pragma = verify.CreateCommand();
            pragma.CommandText = "PRAGMA table_info(invoices);";
            using var reader = pragma.ExecuteReader();
            var columns = new HashSet<string>(StringComparer.Ordinal);
            while (reader.Read())
            {
                columns.Add(reader.GetString(1));
            }

            Assert.Contains("revoked_at", columns);
            Assert.Contains("revocation_reason", columns);
            Assert.Contains("revoked_by_device_id", columns);
            Assert.Contains("revocation_operation_id", columns);
        }
        finally
        {
            try { Directory.Delete(directory, recursive: true); }
            catch (DirectoryNotFoundException) { }
        }
    }

    [Fact]
    public async Task InvoiceRevocationRequiresManagerLevelAndLeavesInvoiceIssuedWhenDenied()
    {
        var storeId = Guid.NewGuid();
        var owner = await _api.Owner(storeId, Guid.NewGuid(), Guid.NewGuid());

        var draft = await _api.Post($"/v1/stores/{storeId:D}/invoices/drafts", new
        {
            operation_id = "revoke-auth-draft",
            service_type = "SALE",
            customer_phone = "+989120000102"
        }, owner.Token);
        Assert.Equal(HttpStatusCode.OK, draft.StatusCode);
        var invoiceId = draft.Body.GetProperty("response").GetProperty("invoice").GetProperty("invoice_id").GetGuid();

        var item = await _api.Post($"/v1/stores/{storeId:D}/invoices/{invoiceId:D}/items", new
        {
            operation_id = "revoke-auth-item",
            service_type = "SALE",
            description = "Authorization test item",
            quantity_millis = 1_000,
            unit_price_rials = 1_000
        }, owner.Token);
        Assert.Equal(HttpStatusCode.OK, item.StatusCode);

        var issued = await _api.Post($"/v1/stores/{storeId:D}/invoices/{invoiceId:D}/issue", new
        {
            operation_id = "revoke-auth-issue",
            service_type = "SALE"
        }, owner.Token);
        Assert.Equal(HttpStatusCode.OK, issued.StatusCode);

        var operatorDevice = await _api.Pair(owner, storeId, Guid.NewGuid());
        var denied = await _api.Post($"/v1/stores/{storeId:D}/invoices/{invoiceId:D}/revoke", new
        {
            operation_id = "revoke-auth-denied",
            reason = "Operator must not revoke"
        }, operatorDevice.Session.Token);

        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal("INSUFFICIENT_LEVEL", denied.Body.GetProperty("code").GetString());
        Assert.Equal(InvoiceStatus.Issued, _factory.Store.GetInvoice(storeId, invoiceId)!.Status);
    }

    public void Dispose()
    {
        _api.Dispose();
        _factory.Dispose();
    }
}
