using System.Net;
using System.Text;
using Xunit;

namespace Kandoo.App.Tests;

public sealed class LanHubDisplayCodeGrantResolverTests
{
    private const string StoreId = "11111111-1111-1111-1111-111111111111";

    private static readonly Uri HubOne = new("http://192.168.1.20:54573");
    private static readonly Uri Printer = new("http://192.168.1.30:54573");

    [Fact]
    public async Task Resolved_Grant_Uses_The_Address_That_Answered_And_The_Typed_Code_As_Proof()
    {
        var handler = new RoutingHandler(request => request.RequestUri!.Host switch
        {
            "192.168.1.20" => Json(HttpStatusCode.OK,
                $"{{\"status\":\"PAIRING_GRANT_RESOLVED\",\"pairing_id\":\"pair-1\",\"store_id\":\"{StoreId}\",\"hub_endpoint\":\"https://hub.lan\"}}"),
            _ => new HttpResponseMessage(HttpStatusCode.NotFound)
        });
        using var client = new HttpClient(handler);
        var resolver = new LanHubDisplayCodeGrantResolver(client, () => [Printer, HubOne]);

        var grant = await resolver.ResolveAsync("AB12CD9EF0");

        Assert.Equal("pair-1", grant.PairingId);
        Assert.Equal("AB12CD9EF0", grant.Nonce);
        Assert.Equal(Guid.Parse(StoreId), grant.StoreId);
        Assert.Equal("http://192.168.1.20:54573", grant.HubEndpoint);
        Assert.Contains(handler.Requests, request => request.Method == HttpMethod.Post
            && request.Path == "/v1/pairing-grants/resolve");
    }

    [Theory]
    [InlineData(HttpStatusCode.Gone, PairingFailureKind.Expired)]
    [InlineData(HttpStatusCode.Conflict, PairingFailureKind.Reused)]
    public async Task Hub_Answers_Expired_And_Reused_Are_Reported(HttpStatusCode status, PairingFailureKind expected)
    {
        using var client = new HttpClient(new RoutingHandler(_ => Json(status, "{\"code\":\"X\"}")));
        var resolver = new LanHubDisplayCodeGrantResolver(client, () => [HubOne]);

        var error = await Assert.ThrowsAsync<PhonePairingException>(() => resolver.ResolveAsync("AB12CD9EF0"));

        Assert.Equal(expected, error.Kind);
    }

    [Fact]
    public async Task Unknown_Code_Is_Reported_Only_When_A_Kandoo_Hub_Said_So()
    {
        using var client = new HttpClient(new RoutingHandler(request => request.RequestUri!.Host switch
        {
            "192.168.1.20" => Json(HttpStatusCode.BadRequest, "{\"code\":\"PAIRING_INVALID\"}"),
            _ => Json(HttpStatusCode.BadRequest, "<html>bad request</html>")
        }));
        var resolver = new LanHubDisplayCodeGrantResolver(client, () => [Printer, HubOne]);

        var error = await Assert.ThrowsAsync<PhonePairingException>(() => resolver.ResolveAsync("AB12CD9EF0"));

        Assert.Equal(PairingFailureKind.InvalidCode, error.Kind);
    }

    [Fact]
    public async Task No_Hub_On_The_Network_Reports_Hub_Unavailable()
    {
        using var client = new HttpClient(new RoutingHandler(_ => throw new HttpRequestException("refused")));
        var resolver = new LanHubDisplayCodeGrantResolver(client, () => [Printer, HubOne]);

        var error = await Assert.ThrowsAsync<PhonePairingException>(() => resolver.ResolveAsync("AB12CD9EF0"));

        Assert.Equal(PairingFailureKind.HubUnavailable, error.Kind);
    }

    [Fact]
    public async Task A_Foreign_Service_That_Answers_200_Without_The_Contract_Is_Ignored()
    {
        using var client = new HttpClient(new RoutingHandler(_ => Json(HttpStatusCode.OK, "{\"hello\":\"world\"}")));
        var resolver = new LanHubDisplayCodeGrantResolver(client, () => [Printer]);

        var error = await Assert.ThrowsAsync<PhonePairingException>(() => resolver.ResolveAsync("AB12CD9EF0"));

        Assert.Equal(PairingFailureKind.HubUnavailable, error.Kind);
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private sealed record SeenRequest(HttpMethod Method, string Path);

    private sealed class RoutingHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<SeenRequest> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            lock (Requests)
            {
                Requests.Add(new SeenRequest(request.Method, request.RequestUri!.AbsolutePath));
            }

            return Task.FromResult(respond(request));
        }
    }
}
