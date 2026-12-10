using System.Net;
using System.Text;
using System.Text.Json;
using Kandoo.App;
using Xunit;

namespace Kandoo.App.Tests;

public sealed class InvoiceCustomerNumberTests
{
    [Fact]
    public void NumberIsRequiredUnlessExplicitlyDeclined()
    {
        Assert.False(InvoiceCustomerNumber.TryCreate(true, "  ", out var missing, out var notDeclined));
        Assert.Null(missing);
        Assert.False(notDeclined);
        Assert.True(InvoiceCustomerNumber.TryCreate(true, " 09123456789 ", out var phone, out var declined));
        Assert.Equal("09123456789", phone);
        Assert.False(declined);
        Assert.True(InvoiceCustomerNumber.TryCreate(false, "09123456789", out phone, out declined));
        Assert.Null(phone);
        Assert.True(declined);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DraftSendsEitherPhoneOrExplicitDecline(bool declined)
    {
        string? sent = null;
        using var handler = new CapturingHandler(async request =>
        {
            sent = await request.Content!.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"response\":{\"invoice\":{\"invoice_id\":\"synthetic-invoice\"}}}", Encoding.UTF8, "application/json")
            };
        });
        using var client = new HttpClient(handler);
        var source = new HubInvoiceDataSource(client, new HubConnectionSettings("http://localhost:54573", Guid.NewGuid(), "synthetic-token"));
        await source.CreateDraftAsync("synthetic-operation", "SALE", declined ? null : "09123456789", customerPhoneDeclined: declined);
        using var json = JsonDocument.Parse(sent!);
        Assert.Equal(!declined, json.RootElement.TryGetProperty("customer_phone", out _));
        Assert.Equal(declined, json.RootElement.TryGetProperty("customer_phone_declined", out var flag));
        if (declined) Assert.True(flag.GetBoolean());
    }

    [Fact]
    public async Task MissingPhoneDoesNotSendARequest()
    {
        var sent = false;
        using var handler = new CapturingHandler(_ => { sent = true; return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)); });
        using var client = new HttpClient(handler);
        var source = new HubInvoiceDataSource(client, new HubConnectionSettings("http://localhost:54573", Guid.NewGuid(), "synthetic-token"));
        await Assert.ThrowsAsync<ArgumentException>(() => source.CreateDraftAsync("synthetic-operation", "SALE"));
        Assert.False(sent);
    }

    private sealed class CapturingHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => respond(request);
    }
}
