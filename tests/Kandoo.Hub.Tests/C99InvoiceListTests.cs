using System.Net;
using Xunit;

namespace Kandoo.Hub.Tests;

/// <summary>
/// C-99: GET /v1/stores/{store_id}/invoices — route, device scoping, the
/// customer_phone_declined / sms_status filters, and cursor pagination.
/// </summary>
public sealed class C99InvoiceListTests : IDisposable
{
    private readonly string _outboxDirectory = Path.Combine(
        Path.GetTempPath(), "kandoo-c99-outbox", Guid.NewGuid().ToString("N"));
    private readonly HubApiFactory _factory;
    private readonly HubApiClient _api;

    public C99InvoiceListTests()
    {
        _factory = new HubApiFactory(_outboxDirectory);
        _api = new HubApiClient(_factory);
    }

    [Fact]
    public async Task C99_PayableRials_EqualsTheSumOfTheLineTotals()
    {
        var storeId = Guid.NewGuid();
        var owner = await _api.Owner(storeId, Guid.NewGuid(), Guid.NewGuid());
        var device = await _api.Pair(owner, storeId, Guid.NewGuid());

        // An issued invoice with two recorded lines: 1 × 2000 and 3 × 1000 rials → 5000.
        var issuedId = await IssueLinesAsync(storeId, device.Session.Token, "c99-payable", new (string, long, long)[]
        {
            ("c99-payable-line-1", 1_000L, 2_000L),
            ("c99-payable-line-2", 3_000L, 1_000L)
        });

        // A phone-declined draft that never issues: one line, 7 × 900 rials → 6300.
        var draft = await _api.Post($"/v1/stores/{storeId:D}/invoices/drafts", new
        {
            operation_id = "c99-payable-declined-draft",
            service_type = "SALE",
            customer_phone_declined = true
        }, device.Session.Token);
        Assert.Equal(HttpStatusCode.OK, draft.StatusCode);
        var draftId = draft.Body.GetProperty("response").GetProperty("invoice").GetProperty("invoice_id").GetGuid();
        var draftItem = await _api.Post($"/v1/stores/{storeId:D}/invoices/{draftId:D}/items", new
        {
            operation_id = "c99-payable-draft-item",
            service_type = "SALE",
            description = "قلم پیش‌نویس",
            quantity_millis = 7_000,
            unit_price_rials = 900
        }, device.Session.Token);
        Assert.Equal(HttpStatusCode.OK, draftItem.StatusCode);

        var list = await _api.Get($"/v1/stores/{storeId:D}/invoices", device.Session.Token);
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        var rows = list.Body.GetProperty("items").EnumerateArray().ToList();
        var issuedRow = rows.Single(element => element.GetProperty("invoice_id").GetGuid() == issuedId);
        Assert.Equal("ISSUED", issuedRow.GetProperty("status").GetString());
        Assert.Equal(5000, issuedRow.GetProperty("payable_rials").GetInt64());
        var draftRow = rows.Single(element => element.GetProperty("invoice_id").GetGuid() == draftId);
        Assert.Equal("DRAFT", draftRow.GetProperty("status").GetString());
        Assert.Equal(6300, draftRow.GetProperty("payable_rials").GetInt64());
    }

    private async Task<Guid> IssueLinesAsync(
        Guid storeId,
        string token,
        string operationId,
        IReadOnlyList<(string OperationId, long QuantityMillis, long UnitPriceRials)> lines)
    {
        var draft = await _api.Post($"/v1/stores/{storeId:D}/invoices/drafts", new
        {
            operation_id = $"{operationId}-draft",
            service_type = "SALE",
            customer_phone = "+989120000101"
        }, token);
        Assert.Equal(HttpStatusCode.OK, draft.StatusCode);
        var invoiceId = draft.Body.GetProperty("response").GetProperty("invoice").GetProperty("invoice_id").GetGuid();
        foreach (var (lineOperationId, quantityMillis, unitPriceRials) in lines)
        {
            var item = await _api.Post($"/v1/stores/{storeId:D}/invoices/{invoiceId:D}/items", new
            {
                operation_id = lineOperationId,
                service_type = "SALE",
                description = "قلم آزمایشی",
                quantity_millis = quantityMillis,
                unit_price_rials = unitPriceRials
            }, token);
            Assert.Equal(HttpStatusCode.OK, item.StatusCode);
        }

        var issue = await _api.Post($"/v1/stores/{storeId:D}/invoices/{invoiceId:D}/issue", new
        {
            operation_id = $"{operationId}-issue",
            service_type = "SALE"
        }, token);
        Assert.Equal(HttpStatusCode.OK, issue.StatusCode);
        return invoiceId;
    }

    [Fact]
    public async Task C99_TheWholeJourney_IsListedWithItsStatus()
    {
        var storeId = Guid.NewGuid();
        var owner = await _api.Owner(storeId, Guid.NewGuid(), Guid.NewGuid());
        var device = await _api.Pair(owner, storeId, Guid.NewGuid());
        var invoiceId = await IssueOneAsync(storeId, device.Session.Token, "c99-a", declined: false);

        var list = await _api.Get($"/v1/stores/{storeId:D}/invoices", device.Session.Token);
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.Equal("OK", list.Body.GetProperty("status").GetString());
        Assert.Equal(1, list.Body.GetProperty("total_count").GetInt64());
        Assert.Null(list.Body.GetProperty("next_cursor").GetString());
        var item = Assert.Single(list.Body.GetProperty("items").EnumerateArray());
        Assert.Equal(invoiceId, item.GetProperty("invoice_id").GetGuid());
        Assert.Equal("ISSUED", item.GetProperty("status").GetString());
        Assert.Equal(1, item.GetProperty("display_number").GetInt64());
        Assert.Equal(2000, item.GetProperty("payable_rials").GetInt64());
        Assert.False(item.GetProperty("customer_phone_declined").GetBoolean());
        Assert.Equal("+989120000101", item.GetProperty("customer_phone").GetString());
        Assert.Equal("WRITTEN", item.GetProperty("sms_status").GetString());
        Assert.False(list.Body.GetProperty("device_scoped").GetBoolean());
    }

    [Fact]
    public async Task C99_TheSellerSeesOnlyHisOwnDeviceInvoices()
    {
        var storeId = Guid.NewGuid();
        var owner = await _api.Owner(storeId, Guid.NewGuid(), Guid.NewGuid());
        var seller = await PairWithLevelAsync(owner, storeId, Guid.NewGuid(), HubOperatorLevel.Seller);
        var operatorDevice = await _api.Pair(owner, storeId, Guid.NewGuid());

        await IssueOneAsync(storeId, seller.Session.Token, "c99-seller-1", declined: false);
        await IssueOneAsync(storeId, operatorDevice.Session.Token, "c99-operator-1", declined: false);

        var sellerList = await _api.Get($"/v1/stores/{storeId:D}/invoices", seller.Session.Token);
        Assert.Equal(HttpStatusCode.OK, sellerList.StatusCode);
        Assert.True(sellerList.Body.GetProperty("device_scoped").GetBoolean());
        Assert.Equal(1, sellerList.Body.GetProperty("total_count").GetInt64());
        var sellerItem = Assert.Single(sellerList.Body.GetProperty("items").EnumerateArray());
        Assert.Equal(seller.Session.DeviceId, sellerItem.GetProperty("created_by_device_id").GetGuid());

        var operatorList = await _api.Get($"/v1/stores/{storeId:D}/invoices", operatorDevice.Session.Token);
        Assert.Equal(HttpStatusCode.OK, operatorList.StatusCode);
        Assert.False(operatorList.Body.GetProperty("device_scoped").GetBoolean());
        Assert.Equal(2, operatorList.Body.GetProperty("total_count").GetInt64());
    }

    [Fact]
    public async Task C99_TheDeclinedAndSmsStatusFilters_SelectTheRightInvoices()
    {
        var storeId = Guid.NewGuid();
        var owner = await _api.Owner(storeId, Guid.NewGuid(), Guid.NewGuid());
        var device = await _api.Pair(owner, storeId, Guid.NewGuid());
        var declinedId = await IssueOneAsync(storeId, device.Session.Token, "c99-declined", declined: true);
        var phoneId = await IssueOneAsync(storeId, device.Session.Token, "c99-phone", declined: false);

        var declined = await _api.Get($"/v1/stores/{storeId:D}/invoices?customer_phone_declined=true", device.Session.Token);
        Assert.Equal(HttpStatusCode.OK, declined.StatusCode);
        var declinedItem = Assert.Single(declined.Body.GetProperty("items").EnumerateArray());
        Assert.Equal(declinedId, declinedItem.GetProperty("invoice_id").GetGuid());
        Assert.True(declinedItem.GetProperty("customer_phone_declined").GetBoolean());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, declinedItem.GetProperty("customer_phone").ValueKind);
        Assert.Equal("NO_CUSTOMER_PHONE", declinedItem.GetProperty("sms_status").GetString());

        var withNumber = await _api.Get($"/v1/stores/{storeId:D}/invoices?customer_phone_declined=false", device.Session.Token);
        var withNumberItem = Assert.Single(withNumber.Body.GetProperty("items").EnumerateArray());
        Assert.Equal(phoneId, withNumberItem.GetProperty("invoice_id").GetGuid());

        var written = await _api.Get($"/v1/stores/{storeId:D}/invoices?sms_status=WRITTEN", device.Session.Token);
        var writtenItem = Assert.Single(written.Body.GetProperty("items").EnumerateArray());
        Assert.Equal(phoneId, writtenItem.GetProperty("invoice_id").GetGuid());

        var noSms = await _api.Get($"/v1/stores/{storeId:D}/invoices?sms_status=NO_CUSTOMER_PHONE", device.Session.Token);
        var noSmsItem = Assert.Single(noSms.Body.GetProperty("items").EnumerateArray());
        Assert.Equal(declinedId, noSmsItem.GetProperty("invoice_id").GetGuid());

        var invalid = await _api.Get($"/v1/stores/{storeId:D}/invoices?sms_status=SENT", device.Session.Token);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal("VALIDATION_ERROR", invalid.Body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task C99_TheListPaginatesWithASignedCursor()
    {
        var storeId = Guid.NewGuid();
        var owner = await _api.Owner(storeId, Guid.NewGuid(), Guid.NewGuid());
        var device = await _api.Pair(owner, storeId, Guid.NewGuid());
        for (var index = 0; index < 3; index++)
        {
            await IssueOneAsync(storeId, device.Session.Token, $"c99-page-{index}", declined: index % 2 == 1);
        }

        var firstPage = await _api.Get($"/v1/stores/{storeId:D}/invoices?limit=2", device.Session.Token);
        Assert.Equal(HttpStatusCode.OK, firstPage.StatusCode);
        Assert.Equal(3, firstPage.Body.GetProperty("total_count").GetInt64());
        Assert.Equal(2, firstPage.Body.GetProperty("items").GetArrayLength());
        var cursor = firstPage.Body.GetProperty("next_cursor").GetString();
        Assert.NotNull(cursor);

        var secondPage = await _api.Get($"/v1/stores/{storeId:D}/invoices?limit=2&cursor={cursor}", device.Session.Token);
        Assert.Equal(HttpStatusCode.OK, secondPage.StatusCode);
        Assert.Equal(1, secondPage.Body.GetProperty("items").GetArrayLength());
        Assert.Null(secondPage.Body.GetProperty("next_cursor").GetString());

        // A cursor minted for another filter never leaks the other filter's page.
        var mismatched = await _api.Get(
            $"/v1/stores/{storeId:D}/invoices?limit=2&customer_phone_declined=true&cursor={cursor}", device.Session.Token);
        Assert.Equal(HttpStatusCode.BadRequest, mismatched.StatusCode);
        Assert.Equal("CURSOR_INVALID", mismatched.Body.GetProperty("code").GetString());
    }

    private async Task<Guid> IssueOneAsync(Guid storeId, string token, string operationId, bool declined)
    {
        object draftBody = declined
            ? new { operation_id = $"{operationId}-draft", service_type = "SALE", customer_phone_declined = true }
            : new { operation_id = $"{operationId}-draft", service_type = "SALE", customer_phone = "+989120000101" };
        var draft = await _api.Post($"/v1/stores/{storeId:D}/invoices/drafts", draftBody, token);
        Assert.Equal(HttpStatusCode.OK, draft.StatusCode);
        var invoiceId = draft.Body.GetProperty("response").GetProperty("invoice").GetProperty("invoice_id").GetGuid();

        var item = await _api.Post($"/v1/stores/{storeId:D}/invoices/{invoiceId:D}/items", new
        {
            operation_id = $"{operationId}-item",
            service_type = "SALE",
            description = "یک قلم",
            quantity_millis = 1_000,
            unit_price_rials = 2_000
        }, token);
        Assert.Equal(HttpStatusCode.OK, item.StatusCode);

        var issue = await _api.Post($"/v1/stores/{storeId:D}/invoices/{invoiceId:D}/issue", new
        {
            operation_id = $"{operationId}-issue",
            service_type = "SALE"
        }, token);
        Assert.Equal(HttpStatusCode.OK, issue.StatusCode);
        return invoiceId;
    }

    private async Task<PairedDevice> PairWithLevelAsync(TestSession owner, Guid storeId, Guid deviceId, string level)
    {
        var grant = await _api.IssueGrant(owner, storeId, level: level);
        Assert.Equal(HttpStatusCode.OK, grant.StatusCode);
        var qr = grant.Body.GetProperty("qr");
        var consume = await _api.Post("/v1/pairing-grants/consume", new
        {
            pairing_id = qr.GetProperty("pairing_id").GetString()!,
            nonce = qr.GetProperty("nonce").GetString()!,
            device_id = deviceId,
            label = "Counter",
            platform = "WINDOWS",
            device_public_key = "test-only-public-key"
        });
        Assert.Equal(HttpStatusCode.OK, consume.StatusCode);
        Assert.Equal("DEVICE_PAIRED", consume.Body.GetProperty("status").GetString());
        Assert.Equal(level, consume.Body.GetProperty("device").GetProperty("operator_level").GetString());
        return new PairedDevice(
            new TestSession(
                consume.Body.GetProperty("session_token").GetString()!,
                consume.Body.GetProperty("session").GetProperty("session_id").GetString()!,
                deviceId,
                null),
            consume.Body.GetProperty("device_credential").GetString()!,
            qr.GetProperty("pairing_id").GetString()!,
            qr.GetProperty("nonce").GetString()!,
            qr,
            consume.Body);
    }

    public void Dispose()
    {
        _api.Dispose();
        _factory.Dispose();
        try
        {
            Directory.Delete(_outboxDirectory, recursive: true);
        }
        catch (DirectoryNotFoundException)
        {
            // Best-effort cleanup only.
        }
    }
}
