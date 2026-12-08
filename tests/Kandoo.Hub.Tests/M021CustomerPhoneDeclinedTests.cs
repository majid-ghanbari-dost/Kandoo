using System.Net;
using System.Text.Json;
using Xunit;

namespace Kandoo.Hub.Tests;

/// <summary>
/// M-021 §2.1: invoice.draft_create accepts no customer_phone when the explicit flag
/// customer_phone_declined=true is present. A draft without a number takes a per-draft
/// lock (never the per-number lock), the flag is stored with the draft and the issued
/// invoice, and the demo SMS path skips these invoices (NO_CUSTOMER_PHONE).
/// The three named test cases: with number (SMS line written), without number and flag
/// (issued normally, no SMS), without number and without flag (rejected).
/// </summary>
public sealed class M021CustomerPhoneDeclinedTests : IDisposable
{
    private readonly string _outboxDirectory = Path.Combine(
        Path.GetTempPath(), "kandoo-m021-outbox", Guid.NewGuid().ToString("N"));
    private readonly HubApiFactory _factory;
    private readonly HubApiClient _api;

    public M021CustomerPhoneDeclinedTests()
    {
        _factory = new HubApiFactory(_outboxDirectory);
        _api = new HubApiClient(_factory);
    }

    [Fact]
    public async Task M021_Case1_WithNumber_WritesTheSmsLine()
    {
        var storeId = Guid.NewGuid();
        var owner = await _api.Owner(storeId, Guid.NewGuid(), Guid.NewGuid());
        var device = await _api.Pair(owner, storeId, Guid.NewGuid());

        var draft = await _api.Post($"/v1/stores/{storeId:D}/invoices/drafts", new
        {
            operation_id = "m021-with-number",
            service_type = "SALE",
            customer_phone = "+989120000101"
        }, device.Session.Token);
        Assert.Equal(HttpStatusCode.OK, draft.StatusCode);
        var invoiceId = draft.Body.GetProperty("response").GetProperty("invoice").GetProperty("invoice_id").GetGuid();
        Assert.False(draft.Body.GetProperty("response").GetProperty("invoice")
            .GetProperty("customer_phone_declined").GetBoolean());
        Assert.Equal("+989120000101", draft.Body.GetProperty("response").GetProperty("lock")
            .GetProperty("customer_phone").GetString());
        Assert.False(draft.Body.GetProperty("response").GetProperty("lock")
            .GetProperty("customer_phone_declined").GetBoolean());

        await AddItemAndIssueAsync(storeId, invoiceId, device.Session.Token, "m021-issue-1");
        var issued = _factory.Store.GetInvoice(storeId, invoiceId)!;
        Assert.Equal("WRITTEN", issued.SmsStatus);
        var log = Path.Combine(_outboxDirectory, "demo-sms.log");
        Assert.True(File.Exists(log));
        Assert.Contains("+989120000101", File.ReadAllText(log), StringComparison.Ordinal);
    }

    [Fact]
    public async Task M021_Case2_WithoutNumberAndWithFlag_IssuesNormallyWithoutSms()
    {
        var storeId = Guid.NewGuid();
        var owner = await _api.Owner(storeId, Guid.NewGuid(), Guid.NewGuid());
        var device = await _api.Pair(owner, storeId, Guid.NewGuid());

        var first = await _api.Post($"/v1/stores/{storeId:D}/invoices/drafts", new
        {
            operation_id = "m021-declined-1",
            service_type = "SALE",
            customer_phone_declined = true
        }, device.Session.Token);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal("SUCCEEDED", first.Body.GetProperty("status").GetString());
        var firstInvoice = first.Body.GetProperty("response").GetProperty("invoice");
        Assert.True(firstInvoice.GetProperty("customer_phone_declined").GetBoolean());
        Assert.Equal(JsonValueKind.Null, first.Body.GetProperty("response").GetProperty("lock")
            .GetProperty("customer_phone").ValueKind);
        Assert.True(first.Body.GetProperty("response").GetProperty("lock")
            .GetProperty("customer_phone_declined").GetBoolean());

        // Per-draft lock: a SECOND declined draft coexists with the first one — the
        // per-number lock is never taken for a phone-declined draft.
        var second = await _api.Post($"/v1/stores/{storeId:D}/invoices/drafts", new
        {
            operation_id = "m021-declined-2",
            service_type = "SALE",
            customer_phone_declined = true
        }, device.Session.Token);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);

        var firstInvoiceId = firstInvoice.GetProperty("invoice_id").GetGuid();
        await AddItemAndIssueAsync(storeId, firstInvoiceId, device.Session.Token, "m021-issue-declined");
        var issued = _factory.Store.GetInvoice(storeId, firstInvoiceId)!;
        Assert.True(issued.CustomerPhoneDeclined);
        Assert.Equal("NO_CUSTOMER_PHONE", issued.SmsStatus);

        var log = Path.Combine(_outboxDirectory, "demo-sms.log");
        Assert.False(File.Exists(log));
    }

    [Fact]
    public async Task M021_Case3_WithoutNumberAndWithoutFlag_IsRejected()
    {
        var storeId = Guid.NewGuid();
        var owner = await _api.Owner(storeId, Guid.NewGuid(), Guid.NewGuid());
        var device = await _api.Pair(owner, storeId, Guid.NewGuid());

        var rejected = await _api.Post($"/v1/stores/{storeId:D}/invoices/drafts", new
        {
            operation_id = "m021-no-number-no-flag",
            service_type = "SALE"
        }, device.Session.Token);
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        Assert.Equal("VALIDATION_ERROR", rejected.Body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task M021_FlagAndNumberTogether_IsRejected()
    {
        var storeId = Guid.NewGuid();
        var owner = await _api.Owner(storeId, Guid.NewGuid(), Guid.NewGuid());
        var device = await _api.Pair(owner, storeId, Guid.NewGuid());

        var rejected = await _api.Post($"/v1/stores/{storeId:D}/invoices/drafts", new
        {
            operation_id = "m021-flag-and-number",
            service_type = "SALE",
            customer_phone = "+989120000101",
            customer_phone_declined = true
        }, device.Session.Token);
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        Assert.Equal("VALIDATION_ERROR", rejected.Body.GetProperty("code").GetString());
    }

    private async Task AddItemAndIssueAsync(Guid storeId, Guid invoiceId, string token, string operationId)
    {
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
            operation_id = operationId,
            service_type = "SALE"
        }, token);
        Assert.Equal(HttpStatusCode.OK, issue.StatusCode);
        Assert.Equal("SUCCEEDED", issue.Body.GetProperty("status").GetString());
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
