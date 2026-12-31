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
        Assert.Equal(HttpStatusCode.OK, named.StatusCode);

        var consume = await _api.Consume(
            pairingId, qr.GetProperty("nonce").GetString()!, Guid.NewGuid(), "phone", "ANDROID");

        Assert.Equal(HttpStatusCode.OK, consume.StatusCode);
        Assert.Equal("علی", consume.Body.GetProperty("device").GetProperty("label").GetString());
    }

    [Fact]
    public async Task PairingGrant_PersistsOperatorNameAndNormalizedMobile_AndExposesAuditHistory()
    {
        var storeId = Guid.NewGuid();
        var deviceId = Guid.NewGuid();
        var owner = await _api.Owner(storeId, Guid.NewGuid(), Guid.NewGuid());
        var grant = await _api.IssueGrant(
            owner, storeId, operatorName: "علی رضایی", operatorMobile: "۰۹۱۲-۳۴۵-۶۷۸۹");
        Assert.Equal(HttpStatusCode.OK, grant.StatusCode);
        var qr = grant.Body.GetProperty("qr");
        var pairingId = qr.GetProperty("pairing_id").GetString()!;
        var nonce = qr.GetProperty("nonce").GetString()!;

        var consume = await _api.Consume(pairingId, nonce, deviceId, "Android phone", "ANDROID");
        Assert.Equal(HttpStatusCode.OK, consume.StatusCode);
        var responseDevice = consume.Body.GetProperty("device");
        Assert.Equal("علی رضایی", responseDevice.GetProperty("operator_name").GetString());
        Assert.Equal("+989123456789", responseDevice.GetProperty("operator_mobile").GetString());

        var stored = Assert.Single(_factory.Store.GetDevices(storeId), item => item.DeviceId == deviceId);
        Assert.Equal("علی رضایی", stored.OperatorName);
        Assert.Equal("+989123456789", stored.OperatorMobile);
        Assert.Equal("علی رضایی", stored.Label);
        var consumedGrant = _factory.Store.ResolvePairingGrantByDisplayCode(
            PairingDisplayCode.Format(nonce), _api.Clock.UtcNow);
        Assert.Equal("PAIRING_REPLAY_REJECTED", consumedGrant.Code);
        Assert.Null(consumedGrant.Grant?.OperatorName);
        Assert.Null(consumedGrant.Grant?.OperatorMobile);

        using (var reopened = new SqliteHubStore(_factory.ConnectionString))
        {
            var afterRestart = Assert.Single(reopened.GetDevices(storeId), item => item.DeviceId == deviceId);
            Assert.Equal("علی رضایی", afterRestart.OperatorName);
            Assert.Equal("+989123456789", afterRestart.OperatorMobile);
        }

        var history = await _api.Get($"/v1/stores/{storeId:D}/device-history", owner.Token);
        Assert.Equal(HttpStatusCode.OK, history.StatusCode);
        var pairedEvent = Assert.Single(history.Body.GetProperty("items").EnumerateArray());
        Assert.Equal("DEVICE_PAIRED", pairedEvent.GetProperty("event_type").GetString());
        Assert.Equal("علی رضایی", pairedEvent.GetProperty("operator_name").GetString());
        Assert.Equal("+989123456789", pairedEvent.GetProperty("operator_mobile").GetString());
    }

    [Fact]
    public async Task LegacyCombinedLabel_IsBackfilledIntoSeparateContactFields()
    {
        var storeId = Guid.NewGuid();
        var deviceId = Guid.NewGuid();
        var owner = await _api.Owner(storeId, Guid.NewGuid(), Guid.NewGuid());
        var grant = await _api.IssueGrant(owner, storeId);
        var qr = grant.Body.GetProperty("qr");
        var pairingId = qr.GetProperty("pairing_id").GetString()!;
        var named = await _api.Post(
            "/v1/pairing-grants/name", new { pairing_id = pairingId, name = "علی رضایی · 09123456789" }, owner.Token);
        Assert.Equal(HttpStatusCode.OK, named.StatusCode);
        var consume = await _api.Consume(pairingId, qr.GetProperty("nonce").GetString()!, deviceId, "Android phone", "ANDROID");
        Assert.Equal(HttpStatusCode.OK, consume.StatusCode);

        using var reopened = new SqliteHubStore(_factory.ConnectionString);
        var migrated = Assert.Single(reopened.GetDevices(storeId), item => item.DeviceId == deviceId);
        Assert.Equal("علی رضایی", migrated.OperatorName);
        Assert.Equal("+989123456789", migrated.OperatorMobile);
    }

    [Fact]
    public async Task PairingGrant_RejectsIncompleteOrInvalidOperatorContact()
    {
        var storeId = Guid.NewGuid();
        var owner = await _api.Owner(storeId, Guid.NewGuid(), Guid.NewGuid());
        var missingMobile = await _api.IssueGrant(owner, storeId, operatorName: "علی");
        var invalidMobile = await _api.IssueGrant(owner, storeId, operatorName: "علی", operatorMobile: "12345");

        Assert.Equal(HttpStatusCode.BadRequest, missingMobile.StatusCode);
        Assert.Equal("OPERATOR_CONTACT_INVALID", missingMobile.Body.GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, invalidMobile.StatusCode);
        Assert.Equal("OPERATOR_CONTACT_INVALID", invalidMobile.Body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task DeviceHistory_RequiresOwnerSession()
    {
        var storeId = Guid.NewGuid();
        var owner = await _api.Owner(storeId, Guid.NewGuid(), Guid.NewGuid());
        var paired = await _api.Pair(owner, storeId, Guid.NewGuid());

        var response = await _api.Get($"/v1/stores/{storeId:D}/device-history", paired.Session.Token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Disconnect_RevokesCurrentSessionsWithoutDeletingDeviceHistory()
    {
        var storeId = Guid.NewGuid();
        var owner = await _api.Owner(storeId, Guid.NewGuid(), Guid.NewGuid());
        var paired = await _api.Pair(owner, storeId, Guid.NewGuid());

        var disconnected = await _api.Post(
            $"/v1/stores/{storeId:D}/devices/{paired.Session.DeviceId:D}/disconnect", new { }, paired.Session.Token);

        Assert.Equal(HttpStatusCode.OK, disconnected.StatusCode);
        Assert.Equal("SESSION_REVOKED", _factory.Store.Authenticate(paired.Session.Token, _api.Clock.UtcNow).Code);
        var registered = Assert.Single(_factory.Store.GetDevices(storeId), item => item.DeviceId == paired.Session.DeviceId);
        Assert.Equal(HubPairingStatus.Active, registered.PairingStatus);
        Assert.Contains(_factory.Store.GetDeviceHistory(storeId), item => item.EventType == "DEVICE_DISCONNECTED");
    }

    [Fact]
    public async Task NamingWithoutTheOwnerSession_IsRefused()
    {
        var response = await _api.Post("/v1/pairing-grants/name", new { pairing_id = "x", name = "y" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
