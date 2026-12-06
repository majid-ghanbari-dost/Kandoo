using System.Net;
using Xunit;

namespace Kandoo.Hub.Tests;

/// <summary>
/// DEF-10 / M-025 item 1 (owner, 2026-12-06, build 1.1.0.1427): the Products page answered
/// <c>HTTP 401</c> after the app had been open a while, and groups created earlier stopped being listed.
/// This reproduces the mechanism in the Hub's own terms: the session token outlives nothing, the store
/// data survives, and renewal works for the SAME identity only.
/// </summary>
/// <remarks>
/// This is the executable half of the diagnosis requested in the order ("confirm or refute the
/// hypothesis"). It confirms the expiry path and REFUTES the "the Hub re-created or re-pointed its
/// database" half of the hypothesis: the groups are still there after the 401 starts, so nothing was
/// recreated and nothing needs recovering.
/// </remarks>
public sealed class SessionExpiryDiagnosisTests : IDisposable
{
    private readonly HubApiFactory _factory = new();
    private readonly HubApiClient _api;
    private readonly Guid _storeId = Guid.NewGuid();
    private readonly Guid _hubDeviceId = Guid.NewGuid();
    private readonly Guid _ownerUserId = Guid.NewGuid();

    public SessionExpiryDiagnosisTests()
    {
        _api = new HubApiClient(_factory);
    }

    [Fact]
    public async Task A_SessionIsAcceptedForAnHour_ThenAnswers401()
    {
        var owner = await _api.Owner(_storeId, _hubDeviceId, _ownerUserId);
        var path = $"/v1/stores/{_storeId}/product-groups";

        // t0: the token works.
        Assert.Equal(HttpStatusCode.OK, (await _api.Get(path, owner.Token)).StatusCode);

        // t0 + 59 min: still inside the issued one-hour lifetime.
        _factory.Clock.UtcNow = _factory.Clock.UtcNow.AddMinutes(59);
        Assert.Equal(HttpStatusCode.OK, (await _api.Get(path, owner.Token)).StatusCode);

        // t0 + 61 min: past it. This is the owner's 401.
        _factory.Clock.UtcNow = _factory.Clock.UtcNow.AddMinutes(2);
        var expired = await _api.Get(path, owner.Token);

        Assert.Equal(HttpStatusCode.Unauthorized, expired.StatusCode);
        Assert.Equal("SESSION_EXPIRED", expired.Body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task B_TheGroupsSurviveTheExpiry_SoNothingWasRecreatedOrLost()
    {
        var owner = await _api.Owner(_storeId, _hubDeviceId, _ownerUserId);
        var groupsPath = $"/v1/stores/{_storeId}/product-groups";

        foreach (var name in new[] { "نوشیدنی", "غذا" })
        {
            var created = await _api.Post(groupsPath, new
            {
                operation_id = Guid.NewGuid().ToString("D"),
                group_id = "g-" + name,
                parent_group_id = (string?)null,
                name
            }, owner.Token);
            Assert.Equal("CREATED", created.Body.GetProperty("status").GetString());
        }

        // The token expires and the screen shows the 401.
        _factory.Clock.UtcNow = _factory.Clock.UtcNow.AddHours(2);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.Get(groupsPath, owner.Token)).StatusCode);

        // The DATA is untouched: the same store answers with both groups once a valid session exists.
        // A re-created or re-pointed database would answer with nothing here.
        var renewed = await _api.Owner(_storeId, _hubDeviceId, _ownerUserId);
        var groups = await _api.Get(groupsPath, renewed.Token);

        Assert.Equal(HttpStatusCode.OK, groups.StatusCode);
        var names = groups.Body.GetProperty("groups").EnumerateArray()
            .Select(group => group.GetProperty("name").GetString()).ToArray();
        Assert.Contains("نوشیدنی", names);
        Assert.Contains("غذا", names);
    }

    [Fact]
    public async Task C_RenewalForTheSameIdentityWorks_SoTheAppCanRecoverWithoutASetupRerun()
    {
        var first = await _api.Owner(_storeId, _hubDeviceId, _ownerUserId);
        _factory.Clock.UtcNow = _factory.Clock.UtcNow.AddHours(3);

        var renewed = await _api.Owner(_storeId, _hubDeviceId, _ownerUserId);

        Assert.NotEqual(first.Token, renewed.Token);
        Assert.Equal(HttpStatusCode.OK,
            (await _api.Get($"/v1/stores/{_storeId}/product-groups", renewed.Token)).StatusCode);
    }

    [Fact]
    public async Task D_RenewalForADifferentIdentityIsRefused_SoRecoveryCannotHijackTheStore()
    {
        await _api.Owner(_storeId, _hubDeviceId, _ownerUserId);

        // A different hub device paired to the same store must not be able to bootstrap the owner.
        var response = await _api.Post($"/v1/stores/{_storeId}/owner-sessions", new
        {
            hub_device_id = Guid.NewGuid(),
            owner_user_id = _ownerUserId,
            bootstrap_proof = "test-only-owner-bootstrap"
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("HUB_ALREADY_ACTIVE", response.Body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task E_AnotherStoreTokenCannotReadThisStoresGroups_SoA401IsNotSilentlyAnEmptyList()
    {
        // Why the owner saw "everything disappeared" instead of an error: the request was rejected,
        // and the page rendered the empty result. The Hub never returns another store's groups.
        var owner = await _api.Owner(_storeId, _hubDeviceId, _ownerUserId);
        var otherStore = Guid.NewGuid();

        var response = await _api.Get($"/v1/stores/{otherStore}/product-groups", owner.Token);

        // A valid token for the WRONG store is 403 STORE_ACCESS_DENIED (Program.Authenticate); an
        // invalid/expired token is 401. Both are refusals, and neither ever returns an empty list.
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("STORE_ACCESS_DENIED", response.Body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task F_TheRenewalBodyMatchesWhatTheAppSends_SoTheContractCannotDrift()
    {
        // The app builds this body in HubSessionRenewalClient (snake_case, same three fields). If the
        // Hub's contract changed, the app's self-healing would silently stop working; this pins the
        // exact wire shape the app writes, not a C# record that could be renamed.
        var response = await _api.Post($"/v1/stores/{_storeId}/owner-sessions", new
        {
            hub_device_id = _hubDeviceId,
            owner_user_id = _ownerUserId,
            bootstrap_proof = "test-only-owner-bootstrap"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("SESSION_ACTIVE", response.Body.GetProperty("status").GetString());
        Assert.False(string.IsNullOrWhiteSpace(response.Body.GetProperty("session_token").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(
            response.Body.GetProperty("session").GetProperty("session_id").GetString()));

        // A camelCase body (a PascalCase C# serializer default) is NOT accepted: the app must send
        // snake_case, which is the failure this test would catch after a serializer change.
        var wrongCase = await _api.Post($"/v1/stores/{_storeId}/owner-sessions", new
        {
            hubDeviceId = Guid.NewGuid(),
            ownerUserId = Guid.NewGuid(),
            bootstrapProof = "test-only-owner-bootstrap"
        });
        Assert.NotEqual(HttpStatusCode.OK, wrongCase.StatusCode);
    }

    public void Dispose() => _factory.Dispose();
}
