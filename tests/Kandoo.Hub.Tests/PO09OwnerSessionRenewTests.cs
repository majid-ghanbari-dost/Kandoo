using System.Net;
using Xunit;

namespace Kandoo.Hub.Tests;

/// <summary>PO-09: an expired owner session must be renewable with the bootstrap proof.</summary>
public sealed class PO09OwnerSessionRenewTests : IDisposable
{
    private const string Proof = "test-only-owner-bootstrap";
    private readonly HubApiFactory _factory = new();
    private readonly HubApiClient _api;

    public PO09OwnerSessionRenewTests()
    {
        _api = new HubApiClient(_factory);
    }

    [Fact]
    public async Task PO09_RenewGivesAWorkingTokenAfterTheFirstSessionExpired()
    {
        var storeId = Guid.NewGuid();
        var owner = await _api.Owner(storeId, Guid.NewGuid(), Guid.NewGuid());

        _api.Clock.UtcNow = _api.Clock.UtcNow.AddHours(2);
        var expired = await _api.Get($"/v1/stores/{storeId:D}/products", owner.Token);
        Assert.Equal(HttpStatusCode.Unauthorized, expired.StatusCode);

        var renewed = await _api.Post($"/v1/stores/{storeId:D}/owner-sessions/renew", new { bootstrap_proof = Proof });
        Assert.Equal(HttpStatusCode.OK, renewed.StatusCode);
        var token = renewed.Body.GetProperty("session_token").GetString()!;
        Assert.NotEqual(owner.Token, token);

        var again = await _api.Get($"/v1/stores/{storeId:D}/products", token);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
    }

    [Fact]
    public async Task PO09_RenewWithWrongProofIsForbidden()
    {
        var storeId = Guid.NewGuid();
        await _api.Owner(storeId, Guid.NewGuid(), Guid.NewGuid());

        var response = await _api.Post($"/v1/stores/{storeId:D}/owner-sessions/renew", new { bootstrap_proof = "wrong-proof" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("OWNER_BOOTSTRAP_INVALID", response.Body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task PO09_RenewForAStoreWithoutAHubIsNotFound()
    {
        var response = await _api.Post($"/v1/stores/{Guid.NewGuid():D}/owner-sessions/renew", new { bootstrap_proof = Proof });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("HUB_NOT_FOUND", response.Body.GetProperty("code").GetString());
    }

    public void Dispose()
    {
        _api.Dispose();
        _factory.Dispose();
    }
}
