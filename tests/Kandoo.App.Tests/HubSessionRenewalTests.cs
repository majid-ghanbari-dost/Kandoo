using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using Kandoo.App;
using Kandoo.App.Logic;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// DEF-10 (M-025 item 1): the owner's build answered <c>HTTP 401</c> on the Products page after the app
/// had been open a while, and existing groups stopped being listed. The Hub issues owner sessions for
/// one hour; the app stored the token with no expiry and no renewal, so every request after that hour
/// was rejected and every list rendered empty.
/// </summary>
public sealed class HubSessionRenewalTests
{
    private static readonly Guid StoreId = Guid.Parse("11111111-1111-4111-8111-111111111111");
    private static readonly Guid HubDeviceId = Guid.Parse("22222222-2222-4222-8222-222222222222");
    private static readonly Guid OwnerUserId = Guid.Parse("33333333-3333-4333-8333-333333333333");

    private static HubSessionRenewal Renewal() =>
        new("http://localhost:54573", StoreId, HubDeviceId, OwnerUserId, "proof-abc");

    [Fact]
    public void IsSessionRejection_OnlyAnExpiredOrInvalidSessionTriggersRenewal()
    {
        // 401 is the expiry/invalid signal. 403 (revoked device / wrong proof) and 409 are real
        // refusals: silently renewing on those would hide a security decision from the owner.
        Assert.True(HubSessionRenewalClient.IsSessionRejection(HttpStatusCode.Unauthorized));
        Assert.False(HubSessionRenewalClient.IsSessionRejection(HttpStatusCode.Forbidden));
        Assert.False(HubSessionRenewalClient.IsSessionRejection(HttpStatusCode.Conflict));
        Assert.False(HubSessionRenewalClient.IsSessionRejection(HttpStatusCode.OK));
    }

    [Fact]
    public void Route_TargetsTheOwnerSessionEndpointOfTheStore()
    {
        Assert.Equal(
            "/v1/stores/11111111-1111-4111-8111-111111111111/owner-sessions",
            HubSessionRenewalClient.Route(StoreId));
    }

    [Fact]
    public void RequestBody_CarriesTheIdentityInTheBody_NotInTheAuthorizationHeader()
    {
        // M-005 §3c: the Hub reads hub_device_id / owner_user_id / bootstrap_proof from the BODY.
        var body = HubSessionRenewalClient.BuildRequestBody(Renewal());

        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;
        Assert.Equal(HubDeviceId, root.GetProperty("hub_device_id").GetGuid());
        Assert.Equal(OwnerUserId, root.GetProperty("owner_user_id").GetGuid());
        Assert.Equal("proof-abc", root.GetProperty("bootstrap_proof").GetString());
    }

    [Fact]
    public void Renew_ReturnsTheNewToken_WhenTheHubRenews()
    {
        var handler = new StubHandler(HttpStatusCode.OK,
            """{"status":"SESSION_ACTIVE","session_token":"new-token-123"}""");

        var result = HubSessionRenewalClient.Renew(Renewal(), new HttpClient(handler));

        Assert.Equal(HubSessionRenewalOutcome.Renewed, result.Outcome);
        Assert.Equal("new-token-123", result.SessionToken);
        Assert.Equal(HttpMethod.Post, handler.LastMethod);
        Assert.Equal("http://localhost:54573/v1/stores/11111111-1111-4111-8111-111111111111/owner-sessions",
            handler.LastUri);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, "OWNER_BOOTSTRAP_INVALID")]
    [InlineData(HttpStatusCode.Conflict, "HUB_ALREADY_ACTIVE")]
    public void Renew_ReportsRefused_WhenTheHubRefusesTheIdentity(HttpStatusCode status, string code)
    {
        var handler = new StubHandler(status, $$"""{"code":"{{code}}"}""");

        var result = HubSessionRenewalClient.Renew(Renewal(), new HttpClient(handler));

        Assert.Equal(HubSessionRenewalOutcome.Refused, result.Outcome);
        Assert.Null(result.SessionToken);
        Assert.Contains(code, result.Detail!, StringComparison.Ordinal);
    }

    [Fact]
    public void Renew_ReportsUnreachable_WhenNothingAnswers()
    {
        // The 1.1.0.1427 case: the Hub the app was talking to was gone.
        var handler = new StubHandler(new HttpRequestException("connection refused"));

        var result = HubSessionRenewalClient.Renew(Renewal(), new HttpClient(handler));

        Assert.Equal(HubSessionRenewalOutcome.Unreachable, result.Outcome);
        Assert.Null(result.SessionToken);
    }

    [Fact]
    public void Renew_ReportsNotConfigured_WhenTheIdentityIsIncomplete()
    {
        var incomplete = Renewal() with { HubDeviceId = Guid.Empty };
        var handler = new StubHandler(HttpStatusCode.OK, """{"session_token":"x"}""");

        var result = HubSessionRenewalClient.Renew(incomplete, new HttpClient(handler));

        Assert.Equal(HubSessionRenewalOutcome.NotConfigured, result.Outcome);
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public void Renew_DoesNotThrow_WhenTheHubAnswersWithoutAToken()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """{"status":"SESSION_ACTIVE"}""");

        var result = HubSessionRenewalClient.Renew(Renewal(), new HttpClient(handler));

        Assert.Equal(HubSessionRenewalOutcome.Refused, result.Outcome);
        Assert.Null(result.SessionToken);
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode? _status;
        private readonly string? _body;
        private readonly Exception? _throw;

        public StubHandler(HttpStatusCode status, string body)
        {
            _status = status;
            _body = body;
        }

        public StubHandler(Exception toThrow) => _throw = toThrow;

        public int Calls { get; private set; }
        public HttpMethod? LastMethod { get; private set; }
        public string? LastUri { get; private set; }

        // DEF-10: HubSessionRenewalClient.Renew sends SYNCHRONOUSLY (it is called from a
        // DelegatingHandler on the request path). HttpMessageHandler's default Send throws
        // NotSupportedException, so a stub that only overrides SendAsync fails every renewal test
        // instead of exercising the client - override both and share the one response builder.
        protected override HttpResponseMessage Send(
            HttpRequestMessage request, CancellationToken cancellationToken) => Respond(request);

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(Respond(request));

        private HttpResponseMessage Respond(HttpRequestMessage request)
        {
            Calls++;
            LastMethod = request.Method;
            LastUri = request.RequestUri?.ToString();
            if (_throw is not null)
            {
                throw _throw;
            }

            return new HttpResponseMessage(_status!.Value)
            {
                Content = new StringContent(_body ?? string.Empty, Encoding.UTF8, "application/json")
            };
        }
    }
}

/// <summary>
/// M-025 item 1 follow-up: the token file must carry the identity renewal needs, and must still load a
/// file written by an older build (the owner's machine has one).
/// </summary>
public sealed class DeviceTokenRecordTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "kandoo-token-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void Record_WithIdentity_CanRenew()
    {
        var folder = Path.Combine(_folder, "full");
        var file = new SharedTokenFile(folder);
        var record = new DeviceTokenRecord(
            "tok",
            Guid.Parse("11111111-1111-4111-8111-111111111111"),
            Guid.Parse("22222222-2222-4222-8222-222222222222"),
            Guid.Parse("33333333-3333-4333-8333-333333333333"));

        file.Save(record);
        var loaded = file.Load();

        Assert.NotNull(loaded);
        Assert.True(loaded!.CanRenewSession);
        Assert.Equal(record.HubDeviceId, loaded.HubDeviceId);
        Assert.Equal(record.OwnerUserId, loaded.OwnerUserId);
    }

    [Fact]
    public void OlderTokenFileWithoutIdentity_StillLoadsButCannotRenew()
    {
        // Exactly what is on the owner's PC: {"token":..., "store_id":...} and nothing else.
        var folder = Path.Combine(_folder, "legacy");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "kandoo.device-token.v1.json"),
            """{"token":"legacy-token","store_id":"11111111-1111-4111-8111-111111111111"}""");

        var loaded = new SharedTokenFile(folder).Load();

        Assert.NotNull(loaded);
        Assert.Equal("legacy-token", loaded!.Token);
        Assert.False(loaded.CanRenewSession);
    }

    [Fact]
    public void NewTokenFile_IsWrittenWithSnakeCaseKeys()
    {
        // The app and the file are read by different builds; the on-disk shape must not drift.
        var folder = Path.Combine(_folder, "shape");
        new SharedTokenFile(folder).Save(new DeviceTokenRecord(
            "tok",
            Guid.Parse("11111111-1111-4111-8111-111111111111"),
            Guid.Parse("22222222-2222-4222-8222-222222222222"),
            Guid.Parse("33333333-3333-4333-8333-333333333333")));

        var json = File.ReadAllText(Path.Combine(folder, "kandoo.device-token.v1.json"));

        Assert.Contains("\"store_id\"", json, StringComparison.Ordinal);
        Assert.Contains("\"hub_device_id\"", json, StringComparison.Ordinal);
        Assert.Contains("\"owner_user_id\"", json, StringComparison.Ordinal);
    }

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); } catch { /* best effort */ }
    }
}

/// <summary>
/// DEF-10: the renewal must be exercised by real requests, not only be able to run. The handler sits on
/// the shared Hub client, so these tests send through the handler (its own InnerHandler is the fake
/// transport) and observe the tokens that actually went out.
/// </summary>
public sealed class HubSessionRenewalHandlerTests
{
    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, int, HttpResponseMessage> _respond;
        private int _calls;

        public StubHandler(Func<HttpRequestMessage, int, HttpResponseMessage> respond) => _respond = respond;

        public List<string?> SeenTokens { get; } = new();
        public List<string> Bodies { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            SeenTokens.Add(request.Headers.Authorization?.Parameter);
            Bodies.Add(request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken));
            _calls++;
            return _respond(request, _calls);
        }
    }

    private static HttpResponseMessage Status(HttpStatusCode code) =>
        new(code) { Content = new StringContent("{}", Encoding.UTF8, "application/json") };

    private static (HubSessionRenewalHandler Handler, StubHandler Stub) Build(
        Func<HttpRequestMessage, int, HttpResponseMessage> respond,
        Func<HubConnectionSettings, string?> renew,
        Func<string> currentToken,
        Guid storeId)
    {
        var settings = new HubConnectionSettings("http://127.0.0.1:54573", storeId, currentToken());
        var stub = new StubHandler(respond);
        var handler = new HubSessionRenewalHandler(
            () => new DeviceTokenRecord(currentToken(), storeId, Guid.NewGuid(), Guid.NewGuid()),
            () => settings,
            renew,
            // The retry creates a client over the SAME transport as InnerHandler. disposeHandler: false
            // matters: HttpClient(handler) otherwise takes ownership, and disposing the retried response
            // (ClientOwnedResponse disposes its client) would dispose the stub the handler still sends
            // through - the next request on the same client then throws ObjectDisposedException.
            () => new HttpClient(stub, disposeHandler: false),
            stub);                        // the first attempt goes through the handler's InnerHandler
        return (handler, stub);
    }

    [Fact]
    public async Task A401_IsRenewedOnce_AndRetriedWithTheNewToken()
    {
        var storeId = Guid.NewGuid();
        var token = "expired-token";
        var (handler, stub) = Build(
            (_, call) => call == 1 ? Status(HttpStatusCode.Unauthorized) : Status(HttpStatusCode.OK),
            _ => { token = "fresh-token"; return token; },
            () => token,
            storeId);

        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:54573/") };
        using var response = await client.GetAsync("/v1/stores/x/products");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new[] { "expired-token", "fresh-token" }, stub.SeenTokens);
        Assert.Equal(1, handler.Renewals);
    }

    [Fact]
    public async Task A403_IsNeverRenewed_ItIsARealRefusal()
    {
        var storeId = Guid.NewGuid();
        var renewals = 0;
        var (handler, stub) = Build(
            (_, _) => Status(HttpStatusCode.Forbidden),
            _ => { renewals++; return "unused"; },
            () => "token",
            storeId);

        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:54573/") };
        using var response = await client.GetAsync("/v1/stores/x/products");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(0, renewals);
        Assert.Single(stub.SeenTokens);
    }

    [Fact]
    public async Task ARefusedRenewal_ReturnsTheOriginal401_InsteadOfRetryingForever()
    {
        var storeId = Guid.NewGuid();
        var (handler, stub) = Build(
            (_, _) => Status(HttpStatusCode.Unauthorized),
            _ => null,   // legacy token file: renewal is not possible
            () => "token",
            storeId);

        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:54573/") };
        using var response = await client.GetAsync("/v1/stores/x/products");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Single(stub.SeenTokens);
        Assert.True(handler.LastRenewalRefused);
        Assert.Equal(0, handler.Renewals);
    }

    [Fact]
    public async Task ALaterRequestUsesTheNewestToken_WithoutAskingThePageToReload()
    {
        var storeId = Guid.NewGuid();
        var token = "old";
        var (handler, stub) = Build(
            (_, call) => call == 1 ? Status(HttpStatusCode.Unauthorized) : Status(HttpStatusCode.OK),
            _ => { token = "new"; return token; },
            () => token,
            storeId);

        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:54573/") };
        using var first = await client.GetAsync("/v1/stores/x/products");
        using var second = await client.GetAsync("/v1/stores/x/products?page=2");

        // The page that keeps paging must not meet a second 401: the new token is used from then on.
        Assert.Equal(new[] { "old", "new", "new" }, stub.SeenTokens);
        Assert.Equal(1, handler.Renewals);
    }

    [Fact]
    public async Task TheRequestBodySurvivesTheRetry()
    {
        var storeId = Guid.NewGuid();
        var (handler, stub) = Build(
            (_, call) => call == 1 ? Status(HttpStatusCode.Unauthorized) : Status(HttpStatusCode.OK),
            _ => "renewed",
            () => "token",
            storeId);

        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:54573/") };
        using var response = await client.PostAsync(
            "/v1/stores/x/product-groups",
            new StringContent("{\"name\":\"لبنیات\"}", Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        // A consumed stream would have sent an empty body on the retry: the create would silently
        // become a different request (and the Hub would answer VALIDATION_ERROR).
        Assert.Equal(new[] { "{\"name\":\"لبنیات\"}", "{\"name\":\"لبنیات\"}" }, stub.Bodies);
    }

    [Fact]
    public async Task TheRetriedResponseBody_IsStillReadable()
    {
        // The retried response wraps a one-shot client, and the wrapper disposes the inner message on the
        // way in. If the body is not detached first, that dispose closes the stream: renewal reports
        // success and the page still gets nothing, which is the DEF-10 symptom wearing a green check.
        var storeId = Guid.NewGuid();
        var (handler, _) = Build(
            (_, call) => call == 1
                ? Status(HttpStatusCode.Unauthorized)
                : new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"groups\":[{\"name\":\"لبنیات\"}]}", Encoding.UTF8, "application/json")
                },
            _ => "renewed",
            () => "token",
            storeId);

        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:54573/") };
        using var response = await client.GetAsync("/v1/stores/x/product-groups");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("لبنیات", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ANetworkFailure_IsNotASessionProblem_AndIsNeverRenewed()
    {
        // No response at all: the Hub is down. That is not a session problem, so nothing is renewed
        // and the exception reaches the page, which renders the store-facing unavailable card.
        var storeId = Guid.NewGuid();
        var renewals = 0;
        var stub = new StubHandler((_, _) => throw new HttpRequestException("connection refused"));
        var handler = new HubSessionRenewalHandler(
            () => new DeviceTokenRecord("token", storeId, Guid.NewGuid(), Guid.NewGuid()),
            () => new HubConnectionSettings("http://127.0.0.1:54573", storeId, "token"),
            _ => { renewals++; return "unused"; },
            () => new HttpClient(stub, disposeHandler: false),
            stub);   // never reached: the failure happens before any response exists

        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:54573/") };
        await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync("/v1/stores/x/products"));

        Assert.Equal(0, renewals);
    }
}
