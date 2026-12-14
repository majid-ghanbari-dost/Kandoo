using System.Net;
using System.Net.Http.Headers;
using Kandoo.App.Logic;
using Xunit;

namespace Kandoo.App.Tests;

public sealed class OwnerSessionRenewalHandlerTests
{
    [Fact]
    public async Task ExpiredOwnerRequestRenewsAndRetriesOnceWithTheFreshToken()
    {
        var storeId = Guid.NewGuid();
        var current = new DeviceTokenRecord("expired-token", storeId);
        var inner = new TokenAwareHandler();
        var renewCalls = 0;
        using var handler = new OwnerSessionRenewalHandler(
            inner,
            _ =>
            {
                renewCalls++;
                current = new DeviceTokenRecord("fresh-token", storeId);
                return Task.FromResult(true);
            },
            () => current);
        using var client = new HttpClient(handler);
        using var request = CreateOwnerRequest(storeId, "expired-token");

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, renewCalls);
        Assert.Equal(new[] { "expired-token", "fresh-token" }, inner.Tokens);
        Assert.Equal("{\"name\":\"sample\"}", inner.Bodies.Last());
    }

    [Fact]
    public async Task UnmarkedOrCustomerRequestIsNeverRetriedWithOwnerCredentials()
    {
        var storeId = Guid.NewGuid();
        var current = new DeviceTokenRecord("owner-token", storeId);
        var inner = new TokenAwareHandler();
        var renewCalls = 0;
        using var handler = new OwnerSessionRenewalHandler(
            inner,
            _ => { renewCalls++; return Task.FromResult(true); },
            () => current);
        using var client = new HttpClient(handler);
        using var request = CreateOwnerRequest(storeId, "customer-token", markAsOwner: false);

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, renewCalls);
        Assert.Single(inner.Tokens);
    }

    [Fact]
    public async Task UsesNewerSavedOwnerTokenWithoutRenewingAgain()
    {
        var storeId = Guid.NewGuid();
        var current = new DeviceTokenRecord("fresh-token", storeId);
        var inner = new TokenAwareHandler();
        var renewCalls = 0;
        using var handler = new OwnerSessionRenewalHandler(
            inner,
            _ => { renewCalls++; return Task.FromResult(true); },
            () => current);
        using var client = new HttpClient(handler);
        using var request = CreateOwnerRequest(storeId, "stale-token");

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, renewCalls);
        Assert.Equal(new[] { "stale-token", "fresh-token" }, inner.Tokens);
    }

    [Fact]
    public void PreemptiveRenewalStartsBeforeTheReportedFifteenMinuteExpiry()
    {
        Assert.True(OwnerSessionRenewal.RenewAfter <= TimeSpan.FromMinutes(5));
    }

    private static HttpRequestMessage CreateOwnerRequest(Guid storeId, string token, bool markAsOwner = true)
    {
        var request = new HttpRequestMessage(
            HttpMethod.Post, $"http://localhost:54573/v1/stores/{storeId:D}/products")
        {
            Content = new StringContent("{\"name\":\"sample\"}")
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (markAsOwner)
            request.Options.Set(HubApiUtilities.OwnerSessionRequestOption, true);
        return request;
    }

    private sealed class TokenAwareHandler : HttpMessageHandler
    {
        public List<string?> Tokens { get; } = new();
        public List<string?> Bodies { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Tokens.Add(request.Headers.Authorization?.Parameter);
            Bodies.Add(request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken));
            return new HttpResponseMessage(
                string.Equals(request.Headers.Authorization?.Parameter, "expired-token", StringComparison.Ordinal)
                    || string.Equals(request.Headers.Authorization?.Parameter, "stale-token", StringComparison.Ordinal)
                    ? HttpStatusCode.Unauthorized
                    : HttpStatusCode.OK)
            {
                Content = new StringContent("{}")
            };
        }
    }
}
