using System.Net;
using System.Text;
using System.Text.Json;

using Kandoo.App;

using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// M-047 Task 1 OFF path: when the store turns the customer-number switch off, the draft carries the
/// decline flag and no phone at all — the Hub contract checked in <c>HubInvoiceApiEndpoints</c> — and
/// the issued invoice may carry the optional customer name the board asks for.
/// </summary>
public sealed class M047InvoiceDeclinedPathTests
{
    private static readonly HubConnectionSettings Settings =
        new("http://localhost:54573", Guid.NewGuid(), "synthetic-token");

    private const string DraftReply = """{"response":{"invoice":{"invoice_id":"inv-9"}}}""";

    [Fact]
    public async Task DeclinedDraftSendsTheFlagAndNoPhone()
    {
        using var handler = new Capture(DraftReply);
        using var client = new HttpClient(handler);
        var source = new HubInvoiceDataSource(client, Settings);

        var invoiceId = await source.CreateDraftAsync(
            "op-declined", "SALE", customerPhone: null, customerPhoneDeclined: true);

        Assert.Equal("inv-9", invoiceId);
        using var body = JsonDocument.Parse(handler.LastBody!);
        Assert.True(body.RootElement.GetProperty("customer_phone_declined").GetBoolean());
        Assert.False(body.RootElement.TryGetProperty("customer_phone", out _));
        Assert.Equal("op-declined", body.RootElement.GetProperty("operation_id").GetString());
        Assert.Equal("SALE", body.RootElement.GetProperty("service_type").GetString());
        Assert.Contains("/invoices/drafts", handler.LastUri!, StringComparison.Ordinal);
        Assert.Equal("synthetic-token", handler.LastToken);
    }

    [Fact]
    public async Task NumberedDraftSendsTheTrimmedPhoneAndNoFlag()
    {
        using var handler = new Capture(DraftReply);
        using var client = new HttpClient(handler);
        var source = new HubInvoiceDataSource(client, Settings);

        await source.CreateDraftAsync("op-numbered", "SALE", " 09123456789 ");

        using var body = JsonDocument.Parse(handler.LastBody!);
        Assert.Equal("09123456789", body.RootElement.GetProperty("customer_phone").GetString());
        Assert.False(body.RootElement.TryGetProperty("customer_phone_declined", out _));
    }

    [Fact]
    public async Task IssueCarriesTheOptionalCustomerNameOnlyWhenGiven()
    {
        using var handler = new Capture("""{"status":"OK"}""");
        using var client = new HttpClient(handler);
        var source = new HubInvoiceDataSource(client, Settings);

        await source.IssueAsync("inv-9", "  علی رضایی ");
        using var withName = JsonDocument.Parse(handler.LastBody!);
        Assert.Equal("علی رضایی", withName.RootElement.GetProperty("customer_name").GetString());
        Assert.Contains("/invoices/inv-9/issue", handler.LastUri!, StringComparison.Ordinal);

        await source.IssueAsync("inv-9");
        using var withoutName = JsonDocument.Parse(handler.LastBody!);
        Assert.False(withoutName.RootElement.TryGetProperty("customer_name", out _));
    }

    private sealed class Capture(string replyBody) : HttpMessageHandler
    {
        public string? LastUri { get; private set; }

        public string? LastBody { get; private set; }

        public string? LastToken { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            LastUri = request.RequestUri!.OriginalString;
            LastToken = request.Headers.Authorization?.Parameter;
            LastBody = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(replyBody, Encoding.UTF8, "application/json"),
            };
        }
    }
}
