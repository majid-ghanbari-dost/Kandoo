using System.Net;
using System.Text.Json;
using Xunit;

namespace Kandoo.Hub.Tests;

/// <summary>
/// M-049 (Task 2): the phone asks for the printed «کد اتصال» and the Hub resolves it to the
/// same grant the QR flow uses — single use, expiry and store binding must hold, and the
/// resolve answer must never carry proof material (the full nonce or any proof hash).
/// </summary>
public sealed class DisplayCodeGrantTests : IDisposable
{
    private readonly HubApiFactory _factory = new();
    private readonly HubApiClient _api;

    public DisplayCodeGrantTests()
    {
        _api = new HubApiClient(_factory);
    }

    public void Dispose()
    {
        _factory.Dispose();
    }

    // The same rendering the Windows «دستگاه‌ها» page shows.
    private static string DisplayCodeFor(string nonce) => PairingDisplayCode.Format(nonce);

    private Task<ApiResponse> Resolve(string code) =>
        _api.Post("/v1/pairing-grants/resolve", new { code });

    private static string Status(ApiResponse response) =>
        response.Body.TryGetProperty("status", out var status)
            ? status!.GetString()!
            : response.Body.GetProperty("code").GetString()!;

    [Fact]
    public void PrintedCode_IsEightDigits_PinnedVector()
    {
        // The App test pins the same vector.
        Assert.Equal("78609083", PairingDisplayCode.Format("kandoo-vector-nonce-0001"));
    }

    [Fact]
    public async Task WrongCodes_AreLimited_ThenAllowedAgainAfterTheWindow()
    {
        for (var attempt = 0; attempt < HubPairingAttemptLimit.MaxFailures; attempt++)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await Resolve("00000000")).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await Resolve("00000000")).StatusCode);

        _factory.Clock.UtcNow = _factory.Clock.UtcNow.Add(HubPairingAttemptLimit.Window);

        Assert.Equal(HttpStatusCode.BadRequest, (await Resolve("00000000")).StatusCode);
    }

    [Fact]
    public async Task M049_ResolvePrintedCode_ReturnsDescriptorWithoutProofMaterial()
    {
        var storeId = Guid.NewGuid();
        var owner = await _api.Owner(storeId, Guid.NewGuid(), Guid.NewGuid());
        var issued = await _api.IssueGrant(owner, storeId);
        var nonce = issued.Body.GetProperty("qr").GetProperty("nonce").GetString()!;
        var code = DisplayCodeFor(nonce);

        var resolve = await Resolve(code);
        Assert.Equal(HttpStatusCode.OK, resolve.StatusCode);
        Assert.Equal("PAIRING_GRANT_RESOLVED", resolve.Body.GetProperty("status").GetString());
        Assert.Equal(issued.Body.GetProperty("qr").GetProperty("pairing_id").GetString(),
            resolve.Body.GetProperty("pairing_id").GetString());
        Assert.Equal(storeId, resolve.Body.GetProperty("store_id").GetGuid());
        Assert.Equal("https://hub.lan", resolve.Body.GetProperty("hub_endpoint").GetString());
        Assert.Equal("COMPANION", resolve.Body.GetProperty("device_role").GetString());
        Assert.True(resolve.Body.GetProperty("single_use").GetBoolean());
        // Proof material never crosses the wire in the resolve answer.
        foreach (var property in resolve.Body.EnumerateObject())
        {
            Assert.DoesNotContain("nonce", property.Name, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("proof", property.Name, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("hash", property.Name, StringComparison.OrdinalIgnoreCase);
        }

        var raw = resolve.Body.GetRawText();
        Assert.DoesNotContain(nonce, raw);
    }

    [Fact]
    public async Task M049_ResolveThenConsumeWithPrintedCode_PairsDevice()
    {
        var storeId = Guid.NewGuid();
        var owner = await _api.Owner(storeId, Guid.NewGuid(), Guid.NewGuid());
        var issued = await _api.IssueGrant(owner, storeId);
        var qr = issued.Body.GetProperty("qr");
        var pairingId = qr.GetProperty("pairing_id").GetString()!;
        var nonce = qr.GetProperty("nonce").GetString()!;
        var code = DisplayCodeFor(nonce);
        var deviceId = Guid.NewGuid();

        var resolve = await Resolve(code);
        Assert.Equal(HttpStatusCode.OK, resolve.StatusCode);
        Assert.Equal(pairingId, resolve.Body.GetProperty("pairing_id").GetString());

        // Same call the QR path makes — the typed code travels in `nonce` and the Hub
        // validates it against the display-code hash with a fixed-time comparison.
        var consume = await _api.Consume(pairingId, code, deviceId, "Counter", "ANDROID");
        Assert.Equal(HttpStatusCode.OK, consume.StatusCode);
        Assert.Equal("DEVICE_PAIRED", consume.Body.GetProperty("status").GetString());
        Assert.Equal(deviceId, consume.Body.GetProperty("device").GetProperty("device_id").GetGuid());

        // The grant is dead after one consume — replay in either form is refused.
        var replay = await Resolve(code);
        Assert.Equal(HttpStatusCode.Conflict, replay.StatusCode);
        Assert.Equal("PAIRING_REPLAY_REJECTED", Status(replay));
        var replayConsume = await _api.Consume(pairingId, nonce, Guid.NewGuid(), "Counter", "ANDROID");
        Assert.Equal(HttpStatusCode.Conflict, replayConsume.StatusCode);
        Assert.Equal("PAIRING_REPLAY_REJECTED", Status(replayConsume));
    }

    [Fact]
    public async Task M049_ResolveUnknownCode_IsInvalid()
    {
        var storeId = Guid.NewGuid();
        var owner = await _api.Owner(storeId, Guid.NewGuid(), Guid.NewGuid());
        await _api.IssueGrant(owner, storeId);

        var resolve = await Resolve("ZZZZZZ-ZZZZ");
        Assert.Equal(HttpStatusCode.BadRequest, resolve.StatusCode);
        Assert.Equal("PAIRING_INVALID", Status(resolve));

        var malformed = await Resolve("");
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        Assert.Equal("PAIRING_INVALID", Status(malformed));
    }

    [Fact]
    public async Task M049_ResolveExpiredCode_IsGone_AndConsumeDiesTheSame()
    {
        var storeId = Guid.NewGuid();
        var owner = await _api.Owner(storeId, Guid.NewGuid(), Guid.NewGuid());
        var issued = await _api.IssueGrant(owner, storeId);
        var qr = issued.Body.GetProperty("qr");
        var pairingId = qr.GetProperty("pairing_id").GetString()!;
        var code = DisplayCodeFor(qr.GetProperty("nonce").GetString()!);

        _factory.Clock.UtcNow = _factory.Clock.UtcNow.AddMinutes(6);

        var resolve = await Resolve(code);
        Assert.Equal(HttpStatusCode.Gone, resolve.StatusCode);
        Assert.Equal("PAIRING_EXPIRED", Status(resolve));

        var consume = await _api.Consume(pairingId, code, Guid.NewGuid(), "Counter", "ANDROID");
        Assert.Equal(HttpStatusCode.Gone, consume.StatusCode);
        Assert.Equal("PAIRING_EXPIRED", Status(consume));
    }

    [Fact]
    public async Task M049_PrintedCodeConsume_KeepsTheStoreBindingOfItsGrant()
    {
        var storeId = Guid.NewGuid();
        var owner = await _api.Owner(storeId, Guid.NewGuid(), Guid.NewGuid());
        var issued = await _api.IssueGrant(owner, storeId);
        var qr = issued.Body.GetProperty("qr");
        var code = DisplayCodeFor(qr.GetProperty("nonce").GetString()!);

        var resolve = await Resolve(" " + code + " ");
        Assert.Equal(HttpStatusCode.OK, resolve.StatusCode);
        Assert.Equal(storeId, resolve.Body.GetProperty("store_id").GetGuid());
    }
}
