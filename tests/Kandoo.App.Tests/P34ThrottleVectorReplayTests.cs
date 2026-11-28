using System.Text.Json;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// Cross-lane ACCEPTANCE replay of the P-34 customer throttle vectors
/// (docs/vectors/customer-api-throttle-v1-2-proposed.json — proposed by PHP-B in
/// kandoo-cloud-php Q-P34-02, byte-identical copy; their CustomerThrottleVectorTest
/// replays the same file against the real PHP server). The server side here is
/// P34ThrottleServer, a double of the measured read-budget semantics: fixed
/// 1-minute buckets per peer AND per session, denied requests not counted, unknown
/// Bearer is 401 without consuming budget. The client under test is the real
/// CustomerApiClient — the exact HTTP code the customer mode uses. Emulator-free.
/// </summary>
public sealed class P34ThrottleVectorReplayTests
{
    private const string VectorsRelativePath = "docs/vectors/customer-api-throttle-v1-2-proposed.json";

    public static TheoryData<string> ScenarioCases => new()
    {
        "session-budget",
        "peer-budget",
        "session-resume",
    };

    // Theory (not one big Fact) so the failing case NAME pinpoints the scenario.
    [Theory]
    [MemberData(nameof(ScenarioCases))]
    public async Task P34_Throttle_Vector_Replay(string scenarioId)
    {
        using var vectors = JsonDocument.Parse(
            File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(VectorsRelativePath)));
        var root = vectors.RootElement;
        var setup = root.GetProperty("setup");
        var scenario = root.GetProperty("scenarios").EnumerateArray()
            .First(s => s.GetProperty("id").GetString() == scenarioId);
        var limits = scenario.GetProperty("limits");

        var server = new P34ThrottleServer(
            setup.GetProperty("clock_unix").GetInt64(),
            limits.GetProperty("read_ip_limit_per_minute").GetInt32(),
            limits.GetProperty("read_session_limit_per_minute").GetInt32());
        server.RegisterSession(
            setup.GetProperty("session_a").GetString()!, setup.GetProperty("session_expires_at").GetInt64());
        server.RegisterSession(
            setup.GetProperty("session_b").GetString()!, setup.GetProperty("session_expires_at").GetInt64());
        RegisterCannedBodies(root, setup, server);

        var values = TemplateValues(setup);
        using var client = new CustomerApiClient("http://p34.synthetic.test", CustomerDeviceId.New(), server);

        foreach (var step in scenario.GetProperty("steps").EnumerateArray())
        {
            var stepId = step.GetProperty("id").GetString()!;
            if (step.TryGetProperty("advance_seconds", out var advance))
            {
                server.Advance(advance.GetInt64());
                continue;
            }

            server.CurrentPeer = step.TryGetProperty("peer", out var stepPeer)
                ? stepPeer.GetString()!
                : scenario.GetProperty("peer").GetString()!;

            var path = Expand(step.GetProperty("path").GetString()!, values);
            var headers = step.GetProperty("headers");
            var authorization = Expand(headers.GetProperty("authorization").GetString()!, values);
            var token = authorization.Substring("Bearer ".Length);
            var expect = step.GetProperty("expect");
            var expectedHttp = expect.GetProperty("http").GetInt32();

            var observed = await DispatchAsync(client, token, path);
            Assert.True(expectedHttp == observed.HttpStatus,
                $"[{scenarioId}/{stepId}] expected HTTP {expectedHttp}, got {observed.HttpStatus}");

            if (expect.TryGetProperty("headers", out var expectHeaders))
            {
                if (expectHeaders.TryGetProperty("Retry-After", out var retryAfter))
                {
                    // Header values are JSON strings ("60"), not numbers.
                    var expectedRetryAfter = retryAfter.ValueKind == JsonValueKind.String
                        ? int.Parse(retryAfter.GetString()!, System.Globalization.CultureInfo.InvariantCulture)
                        : retryAfter.GetInt32();
                    Assert.True(expectedRetryAfter == observed.RetryAfterSeconds,
                        $"[{scenarioId}/{stepId}] Retry-After {expectedRetryAfter} expected, got {observed.RetryAfterSeconds?.ToString() ?? "null"}");
                }
            }

            if (expectedHttp == 200)
            {
                Assert.True(observed.IsSuccess,
                    $"[{scenarioId}/{stepId}] 200 step must be a client success with a value");
                AssertBodySubset(
                    scenarioId,
                    stepId,
                    ExpandElement(expect.GetProperty("body"), values),
                    JsonDocument.Parse(observed.RawBody!).RootElement);
            }
            else if (expectedHttp == 429)
            {
                // Client obligations: RATE_LIMITED = retry later, NOT an auth failure.
                Assert.Equal(CustomerApiStatus.RateLimited, observed.Status);
                Assert.False(observed.IsSuccess);
                Assert.False(observed.ClearsSession,
                    $"[{scenarioId}/{stepId}] 429 must never clear the session");
            }
            else if (expectedHttp == 401)
            {
                Assert.Equal(CustomerApiStatus.Unauthenticated, observed.Status);
                Assert.True(observed.ClearsSession,
                    $"[{scenarioId}/{stepId}] 401 UNAUTHENTICATED is the ONLY session-clearing status");
                Assert.Null(observed.RetryAfterSeconds);
            }
        }
    }

    // Obligation pin, independent of the file: a full budget yields 429 + Retry-After
    // and the session survives; only 401 clears it.
    [Fact]
    public async Task P34_Obligation_429_Keeps_The_Session_And_Surfaces_RetryAfter()
    {
        var server = new P34ThrottleServer(clockUnix: 1767323045, peerLimitPerMinute: 100, sessionLimitPerMinute: 1);
        server.RegisterSession("token-a", expiresAt: 1767326645);
        server.RegisterBody("/v1/customer/invoices", "{\"stores\": []}");
        using var client = new CustomerApiClient("http://p34.synthetic.test", CustomerDeviceId.New(), server);

        var first = await client.ListInvoicesAsync("token-a");
        Assert.True(first.IsSuccess);

        var throttled = await client.ListInvoicesAsync("token-a");
        Assert.False(throttled.IsSuccess);
        Assert.Equal(CustomerApiStatus.RateLimited, throttled.Status);
        Assert.Equal(60, throttled.RetryAfterSeconds);
        Assert.Empty(throttled.Value!.Stores); // a 429 carries no invoice data
        Assert.False(CustomerSessionPolicy.ShouldClearSession(throttled));
    }

    private static async Task<Observed> DispatchAsync(
        CustomerApiClient client, string token, string path)
    {
        if (path == "/v1/customer/invoices")
        {
            return Observe(await client.ListInvoicesAsync(token));
        }

        if (path == "/v1/customer/session")
        {
            return Observe(await client.GetSessionAsync(token));
        }

        var parts = path.Split('/');
        return Observe(await client.GetInvoiceAsync(token, parts[4], parts[5]));
    }

    private static Observed Observe<T>(CustomerApiResult<T> result) => new(
        result.HttpStatus,
        result.Status,
        result.IsSuccess,
        result.RawBody,
        result.RetryAfterSeconds,
        CustomerSessionPolicy.ShouldClearSession(result));

    /// <summary>Test-local projection of the typed client result.</summary>
    private sealed record Observed(
        int HttpStatus,
        string Status,
        bool IsSuccess,
        string? RawBody,
        int? RetryAfterSeconds,
        bool ClearsSession);

    private static void RegisterCannedBodies(JsonElement root, JsonElement setup, P34ThrottleServer server)
    {
        var values = TemplateValues(setup);
        string? list = null, detail = null, resume = null;
        foreach (var scenario in root.GetProperty("scenarios").EnumerateArray())
        {
            foreach (var step in scenario.GetProperty("steps").EnumerateArray())
            {
                if (!step.TryGetProperty("expect", out var expect) || expect.GetProperty("http").GetInt32() != 200)
                {
                    continue;
                }

                var path = Expand(step.GetProperty("path").GetString()!, values);
                var body = JsonSerializer.Serialize(ExpandElement(expect.GetProperty("body"), values));
                if (path == "/v1/customer/invoices") { list ??= body; }
                else if (path == "/v1/customer/session") { resume ??= body; }
                else { detail ??= body; }
            }
        }

        server.RegisterBody("/v1/customer/invoices", list!);
        server.RegisterBody("/v1/customer/invoices/{ids}", detail!);
        server.RegisterBody("/v1/customer/session", resume!);
    }

    private static Dictionary<string, string> TemplateValues(JsonElement setup) => new(StringComparer.Ordinal)
    {
        ["phone"] = setup.GetProperty("phone").GetString()!,
        ["session_a"] = setup.GetProperty("session_a").GetString()!,
        ["session_b"] = setup.GetProperty("session_b").GetString()!,
        ["store"] = setup.GetProperty("store").GetString()!,
        ["invoice"] = setup.GetProperty("invoice").GetString()!,
    };

    private static string Expand(string text, Dictionary<string, string> values)
    {
        foreach (var (key, value) in values)
        {
            text = text.Replace("{{" + key + "}}", value, StringComparison.Ordinal);
        }

        return text;
    }

    private static JsonElement ExpandElement(JsonElement element, Dictionary<string, string> values)
    {
        var expanded = Expand(element.GetRawText(), values);
        return JsonDocument.Parse(expanded).RootElement.Clone();
    }

    private static void AssertBodySubset(
        string scenarioId, string stepId, JsonElement expected, JsonElement actual)
    {
        switch (expected.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in expected.EnumerateObject())
                {
                    Assert.True(actual.TryGetProperty(property.Name, out var actualValue),
                        $"[{scenarioId}/{stepId}] body missing property {property.Name}");
                    AssertBodySubset(scenarioId, stepId, property.Value, actualValue);
                }

                break;
            case JsonValueKind.Array:
                var expectedItems = expected.EnumerateArray().ToList();
                var actualItems = actual.EnumerateArray().ToList();
                Assert.True(expectedItems.Count == actualItems.Count,
                    $"[{scenarioId}/{stepId}] body array length {actualItems.Count}, expected {expectedItems.Count}");
                for (var i = 0; i < expectedItems.Count; i++)
                {
                    AssertBodySubset(scenarioId, stepId, expectedItems[i], actualItems[i]);
                }

                break;
            default:
                Assert.True(expected.GetRawText() == actual.GetRawText(),
                    $"[{scenarioId}/{stepId}] body value {actual.GetRawText()}, expected {expected.GetRawText()}");
                break;
        }
    }
}
