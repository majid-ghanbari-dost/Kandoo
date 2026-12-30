using System.Net;
using Xunit;

namespace Kandoo.Hub.Tests;

public sealed class OperatorNameTests : IDisposable
{
    private readonly HubApiFactory _factory = new();
    private readonly HubApiClient _api;

    public OperatorNameTests()
    {
        _api = new HubApiClient(_factory);
    }

    public void Dispose()
    {
        _factory.Dispose();
    }

    [Fact]
    public async Task TheNameChosenWithTheCode_BecomesTheDeviceLabel()
    {
        var storeId = Guid.NewGuid();
        var owner = await _api.Owner(storeId, Guid.NewGuid(), Guid.NewGuid());
        var qr = (await _api.IssueGrant(owner, storeId)).Body.GetProperty("qr");
        var pairingId = qr.GetProperty("pairing_id").GetString()!;

        var named = await _api.Post(
            "/v1/pairing-grants/name", new { pairing_id = pairingId, name = "علی" }, owner.Token);
        Assert.Equal(HttpStatusCode.NoContent, named.StatusCode);

        var consume = await _api.Consume(
            pairingId, qr.GetProperty("nonce").GetString()!, Guid.NewGuid(), "phone", "ANDROID");

        Assert.Equal(HttpStatusCode.OK, consume.StatusCode);
        Assert.Equal("علی", consume.Body.GetProperty("device").GetProperty("label").GetString());
    }

    [Fact]
    public async Task NamingWithoutTheOwnerSession_IsRefused()
    {
        var response = await _api.Post("/v1/pairing-grants/name", new { pairing_id = "x", name = "y" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
