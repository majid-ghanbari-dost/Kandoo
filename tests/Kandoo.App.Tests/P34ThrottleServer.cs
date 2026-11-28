using System.Net;
using System.Text;
using System.Text.Json;

namespace Kandoo.App.Tests;

/// <summary>
/// SYNTHETIC/TEST-ONLY in-memory double of the PHP Cloud customer API READ BUDGET
/// (P-34 throttle semantics, kandoo-cloud-php docs/vectors/customer-api-throttle-
/// v1-2-proposed.json + its CustomerThrottleVectorTest): fixed 1-minute buckets
/// keyed per client address AND per session, denied requests (429 and 401) are
/// NOT counted, an unknown Bearer is 401 before any budget claim, and a fresh
/// bucket begins after the advertised Retry-After. Serves the vector's canned
/// bodies; the test controls which peer a request "arrives" from and moves the
/// clock with advance_seconds steps. No real data anywhere.
/// </summary>
public sealed class P34ThrottleServer : HttpMessageHandler
{
    private readonly object _gate = new();
    private readonly int _peerLimitPerMinute;
    private readonly int _sessionLimitPerMinute;
    private readonly HashSet<string> _sessions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Budget> _peerBudgets = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Budget> _sessionBudgets = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _bodiesByPattern = new(StringComparer.Ordinal);
    private long _clockUnix;

    public P34ThrottleServer(
        long clockUnix, int peerLimitPerMinute, int sessionLimitPerMinute)
    {
        _clockUnix = clockUnix;
        _peerLimitPerMinute = peerLimitPerMinute;
        _sessionLimitPerMinute = sessionLimitPerMinute;
    }

    /// <summary>The client address the next request "arrives" from (server-side fact).</summary>
    public string CurrentPeer { get; set; } = "192.0.2.10";

    public void Advance(long seconds)
    {
        lock (_gate)
        {
            _clockUnix += seconds;
        }
    }

    public void RegisterSession(string token, long expiresAt) =>
        _sessions.Add(token);

    /// <summary>Canned 200 body for a path pattern (e.g. "/v1/customer/invoices").</summary>
    public void RegisterBody(string pathPattern, string jsonBody) =>
        _bodiesByPattern[pathPattern] = jsonBody;

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var token = request.Headers.Authorization?.Parameter ?? string.Empty;
            var path = request.RequestUri!.AbsolutePath;

            // Unknown Bearer is 401 and consumes NO budget (vectors scenario
            // session-resume step unknown-session-is-401).
            if (!_sessions.Contains(token))
            {
                return Task.FromResult(JsonResponse(HttpStatusCode.Unauthorized, "{\"status\": \"UNAUTHENTICATED\"}"));
            }

            var bucket = _clockUnix / 60;
            var peerBudget = GetBudget(_peerBudgets, CurrentPeer, bucket);
            var sessionBudget = GetBudget(_sessionBudgets, token, bucket);

            if (peerBudget.Count >= _peerLimitPerMinute || sessionBudget.Count >= _sessionLimitPerMinute)
            {
                // 429 denied requests are not counted and never refill the bucket.
                var throttled = JsonResponse(
                    (HttpStatusCode)429, "{\"status\": \"RATE_LIMITED\"}");
                throttled.Headers.RetryCondition = new System.Net.Http.Headers.RetryConditionHeaderValue(
                    TimeSpan.FromSeconds(60));
                throttled.Headers.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue
                {
                    NoStore = true,
                };
                return Task.FromResult(throttled);
            }

            peerBudget.Count++;
            sessionBudget.Count++;
            var pattern = NormalizePattern(path);
            if (!_bodiesByPattern.TryGetValue(pattern, out var body))
            {
                return Task.FromResult(JsonResponse(HttpStatusCode.NotFound, "{\"status\": \"NOT_FOUND\"}"));
            }

            var ok = JsonResponse(HttpStatusCode.OK, body);
            if (pattern.EndsWith("/session", StringComparison.Ordinal))
            {
                ok.Headers.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue
                {
                    NoStore = true,
                };
            }

            return Task.FromResult(ok);
        }
    }

    private static string NormalizePattern(string path) =>
        path.Contains("/invoices/", StringComparison.Ordinal) ? "/v1/customer/invoices/{ids}" : path;

    private static Budget GetBudget(Dictionary<string, Budget> map, string key, long bucket)
    {
        if (!map.TryGetValue(key, out var budget) || budget.Window != bucket)
        {
            budget = new Budget { Window = bucket, Count = 0 };
            map[key] = budget;
        }

        return budget;
    }

    private static HttpResponseMessage JsonResponse(HttpStatusCode status, string json) => new(status)
    {
        Content = new StringContent(json, Encoding.UTF8, "application/json"),
    };

    private sealed class Budget
    {
        public long Window;
        public int Count;
    }

}
