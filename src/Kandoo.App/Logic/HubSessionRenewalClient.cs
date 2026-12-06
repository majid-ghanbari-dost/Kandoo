using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Kandoo.App.Logic;

/// <summary>
/// What the app knows about the local Hub when it needs to recover from an expired session.
/// </summary>
public sealed record HubSessionRenewal(
    string BaseUrl,
    Guid StoreId,
    Guid HubDeviceId,
    Guid OwnerUserId,
    string BootstrapProof);

/// <summary>Outcome of one renewal attempt. Technical: for logs and the copied report only.</summary>
public enum HubSessionRenewalOutcome
{
    /// <summary>A new session token was issued and must replace the stored one.</summary>
    Renewed,

    /// <summary>The Hub answered, but refused. The proof or the binding is wrong.</summary>
    Refused,

    /// <summary>
    /// Nothing answered: the Hub is down, or it restarted on a different port. Not a database problem —
    /// the diagnosis in <c>docs/audits/2026-12-06-DEF-10-session-expiry.md</c> refutes the "re-created db"
    /// explanation, so this value must never be used to justify resetting data.
    /// </summary>
    Unreachable,

    /// <summary>The stored identity is incomplete, so renewal cannot even be attempted.</summary>
    NotConfigured,
}

/// <summary>Result of a renewal attempt.</summary>
public sealed record HubSessionRenewalResult(
    HubSessionRenewalOutcome Outcome,
    string? SessionToken = null,
    string? Detail = null);

/// <summary>
/// Renews the local Hub session when the stored token stopped being accepted.
/// </summary>
/// <remarks>
/// <para>
/// DEF-10 (owner, 2026-12-06, build 1.1.0.1427): the Products page failed with
/// <c>System.InvalidOperationException: Hub product request failed with HTTP 401.</c> and, after the app
/// stayed open, groups created earlier were gone from the screen.
/// </para>
/// <para>
/// Root cause established from the source, not guessed: the Hub issues owner sessions with a
/// <b>one-hour</b> lifetime (<c>Program.cs</c>: <c>now.AddHours(1)</c>) and
/// <c>SqliteHubStore.Access.cs</c> marks an expired session <c>Expired</c> and answers
/// <c>SESSION_EXPIRED</c> (HTTP 401). The app persisted only <c>{token, store_id}</c>
/// (<c>SharedTokenFile.DeviceTokenRecord</c>) with no expiry and no renewal, and every page passed that
/// same token to the Hub, so from the second hour on every request answered 401 and the list simply
/// rendered empty — which reads as "my groups disappeared".
/// </para>
/// <para>
/// The Hub already supports the safe recovery (verified in <c>IssueOwnerSession</c>): re-posting
/// <c>owner-sessions</c> with the SAME bootstrap proof, hub device and owner renews the session, while a
/// different store/role/owner is rejected as <c>OWNER_HUB_MISMATCH</c>. So this type renews, and the app
/// never has to ask the owner to run First-Run Setup again.
/// </para>
/// </remarks>
public static class HubSessionRenewalClient
{
    /// <summary>The Hub route that issues and renews an owner session.</summary>
    public static string Route(Guid storeId) =>
        FormattableString.Invariant($"/v1/stores/{storeId:D}/owner-sessions");

    /// <summary>True when a response code means "the session token is no longer usable".</summary>
    public static bool IsSessionRejection(HttpStatusCode statusCode) =>
        statusCode is HttpStatusCode.Unauthorized;

    /// <summary>
    /// Builds the renewal body. Split out so the wire shape is pinned by a test: the Hub reads
    /// <c>hub_device_id</c>, <c>owner_user_id</c> and <c>bootstrap_proof</c> from the body (M-005 §3c),
    /// NOT from the Authorization header.
    /// </summary>
    public static string BuildRequestBody(HubSessionRenewal renewal)
    {
        ArgumentNullException.ThrowIfNull(renewal);
        return JsonSerializer.Serialize(new
        {
            hub_device_id = renewal.HubDeviceId,
            owner_user_id = renewal.OwnerUserId,
            bootstrap_proof = renewal.BootstrapProof
        });
    }

    /// <summary>
    /// Renews the owner session. Never throws: a failure must become the shared
    /// "سرویس کندو در دسترس نیست" card (or a retry), not an unhandled exception on the UI thread.
    /// </summary>
    public static HubSessionRenewalResult Renew(
        HubSessionRenewal renewal,
        HttpClient? http = null,
        TimeSpan? timeout = null)
    {
        ArgumentNullException.ThrowIfNull(renewal);

        if (renewal.StoreId == Guid.Empty ||
            renewal.HubDeviceId == Guid.Empty ||
            renewal.OwnerUserId == Guid.Empty ||
            string.IsNullOrWhiteSpace(renewal.BootstrapProof) ||
            string.IsNullOrWhiteSpace(renewal.BaseUrl))
        {
            return new HubSessionRenewalResult(
                HubSessionRenewalOutcome.NotConfigured,
                Detail: "store id, hub device id, owner user id, bootstrap proof and base url are required");
        }

        var ownsClient = http is null;
        var client = http ?? new HttpClient { Timeout = timeout ?? TimeSpan.FromSeconds(10) };
        try
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                renewal.BaseUrl.TrimEnd('/') + Route(renewal.StoreId));
            request.Content = new StringContent(
                BuildRequestBody(renewal), Encoding.UTF8, "application/json");
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var response = client.Send(request);
            var body = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();

            if (response.StatusCode == HttpStatusCode.Unauthorized ||
                response.StatusCode == HttpStatusCode.Forbidden ||
                response.StatusCode == HttpStatusCode.Conflict ||
                response.StatusCode == HttpStatusCode.ServiceUnavailable)
            {
                return new HubSessionRenewalResult(
                    HubSessionRenewalOutcome.Refused,
                    Detail: FormattableString.Invariant(
                        $"HTTP {(int)response.StatusCode}: {ReadCode(body)}"));
            }

            if (!response.IsSuccessStatusCode)
            {
                return new HubSessionRenewalResult(
                    HubSessionRenewalOutcome.Unreachable,
                    Detail: FormattableString.Invariant(
                        $"HTTP {(int)response.StatusCode}: {ReadCode(body)}"));
            }

            var token = ReadToken(body);
            return string.IsNullOrWhiteSpace(token)
                ? new HubSessionRenewalResult(
                    HubSessionRenewalOutcome.Refused,
                    Detail: "the Hub answered without a session_token")
                : new HubSessionRenewalResult(HubSessionRenewalOutcome.Renewed, token);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or UriFormatException or InvalidOperationException)
        {
            return new HubSessionRenewalResult(
                HubSessionRenewalOutcome.Unreachable,
                Detail: exception.GetType().Name + ": " + exception.Message);
        }
        finally
        {
            if (ownsClient)
            {
                client.Dispose();
            }
        }
    }

    private static string ReadToken(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.ValueKind == JsonValueKind.Object &&
                   document.RootElement.TryGetProperty("session_token", out var token) &&
                   token.ValueKind == JsonValueKind.String
                ? token.GetString() ?? string.Empty
                : string.Empty;
        }
        catch (JsonException)
        {
            return string.Empty;
        }
    }

    private static string ReadCode(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.ValueKind == JsonValueKind.Object &&
                   document.RootElement.TryGetProperty("code", out var code) &&
                   code.ValueKind == JsonValueKind.String
                ? code.GetString() ?? string.Empty
                : string.Empty;
        }
        catch (JsonException)
        {
            return string.Empty;
        }
    }
}
