using System.Net;
using System.Text;
using Kandoo.App;
using Xunit;

namespace Kandoo.App.Tests;

public sealed class HubInvoicesListDataSourceTests
{
    [Fact]
    public async Task DeclinedInvoiceHasMarkerAndNeverShowsSmsEvenIfServerSendsIt()
    {
        using var handler = new Stub(_ => """
            {"items":[{"display_number":42,"status":"ISSUED","customer_phone_declined":true,"sms_status":"WRITTEN"},
            {"display_number":43,"status":"ISSUED","customer_phone_declined":false,"sms_status":"WRITTEN"}],"next_cursor":"next+/="}
            """);
        using var client = new HttpClient(handler);
        var source = new HubInvoicesListDataSource(client, new HubConnectionSettings("http://localhost:54573", Guid.NewGuid(), "synthetic-token"));
        var page = await source.LoadAsync();
        Assert.Equal("شماره نداده", page.Items[0].CustomerMarker);
        Assert.Null(page.Items[0].SmsLabel);
        Assert.Equal("", page.Items[1].CustomerMarker);
        Assert.Equal("پیامک در صندوق خروجی ثبت شد", page.Items[1].SmsLabel);
        Assert.Equal("next+/=", page.NextCursor);
        Assert.Contains("/invoices?limit=50", handler.LastUri!, StringComparison.Ordinal);
        Assert.Equal("synthetic-token", handler.LastToken);
        await source.LoadAsync(page.NextCursor);
        Assert.Contains("cursor=next%2B%2F%3D", handler.LastUri!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task MissingDeclineFlagFailsClosedRatherThanShowingSms()
    {
        using var handler = new Stub(_ => """{"items":[{"status":"ISSUED","sms_status":"WRITTEN"}]}""");
        using var client = new HttpClient(handler);
        var source = new HubInvoicesListDataSource(client, new HubConnectionSettings("http://localhost:54573", Guid.NewGuid(), "synthetic-token"));
        await Assert.ThrowsAsync<System.Text.Json.JsonException>(() => source.LoadAsync());
    }

    private sealed class Stub(Func<HttpRequestMessage, string> body) : HttpMessageHandler
    {
        public string? LastUri { get; private set; }
        public string? LastToken { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastUri = request.RequestUri!.OriginalString;
            LastToken = request.Headers.Authorization?.Parameter;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body(request), Encoding.UTF8, "application/json")
            });
        }
    }
}
