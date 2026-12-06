using System.Net;
using System.Net.Http;

namespace Kandoo.App.Logic;

/// <summary>
/// Recovers the local Hub session when the Hub stops accepting the stored token, and keeps the
/// persisted token up to date.
/// </summary>
/// <remarks>
/// DEF-10 (owner, 2026-12-06, build 1.1.0.1427): <c>HTTP 401</c> on the Products page, then every list
/// looked empty. The Hub session token is valid for one hour and nothing in the app renewed it. This
/// type is the one place that knows how to renew it, so no page grows its own copy of the logic and no
/// page ever shows the raw 401 text to the store owner (M-025 item 4).
/// </remarks>
public static class HubSessionGuard
{
    /// <summary>
    /// Renews the session and saves the new token, returning it, or null when renewal is impossible.
    /// </summary>
    /// <param name="settings">The settings the page is currently using (its BaseUrl is authoritative).</param>
    /// <param name="http">Injected in tests; a fresh client is used otherwise.</param>
    public static string? TryRenew(HubConnectionSettings? settings, HttpClient? http = null)
    {
        if (settings is null || string.IsNullOrWhiteSpace(settings.BaseUrl))
        {
            return null;
        }

        var renewal = BuildRenewal(settings);
        if (renewal is null)
        {
            return null;
        }

        var result = HubSessionRenewalClient.Renew(renewal, http);
        if (result.Outcome != HubSessionRenewalOutcome.Renewed ||
            string.IsNullOrWhiteSpace(result.SessionToken))
        {
            return null;
        }

        // Persist first: a crash between here and the page's retry must not lose the new token.
        TrySaveToken(renewal, result.SessionToken!);
        return result.SessionToken;
    }

    /// <summary>
    /// Builds the renewal input from the token file plus the live Hub address and proof.
    /// Returns null when the record predates DEF-10 (no identity) or no proof is stored.
    /// </summary>
    public static HubSessionRenewal? BuildRenewal(HubConnectionSettings? settings)
    {
        if (settings is null || string.IsNullOrWhiteSpace(settings.BaseUrl))
        {
            return null;
        }

        var record = new SharedTokenFile().Load();
        if (record is null || !record.CanRenewSession)
        {
            return null;
        }

        var proof = LoadBootstrapProof();
        if (string.IsNullOrWhiteSpace(proof))
        {
            return null;
        }

        return new HubSessionRenewal(
            settings.BaseUrl.TrimEnd('/'),
            record.StoreId == settings.StoreId ? record.StoreId : settings.StoreId,
            record.HubDeviceId,
            record.OwnerUserId,
            proof!);
    }

    /// <summary>The stored owner bootstrap proof, or null when it is missing/unreadable.</summary>
    public static string? LoadBootstrapProof()
    {
        try
        {
            var path = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                HubConnectionResolver.HubBootstrapProofFileName);
            if (!File.Exists(path))
            {
                return null;
            }

            var text = File.ReadAllText(path).Trim();
            return string.IsNullOrWhiteSpace(text) ? null : text;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// Renews the session when a request was rejected as unauthenticated, and reports whether the
    /// caller should retry. Only a 401 triggers renewal: a 403/409 is a real refusal, not an expiry.
    /// </summary>
    public static bool TryRenewAfter(HttpStatusCode statusCode, HubConnectionSettings? settings, HttpClient? http = null) =>
        HubSessionRenewalClient.IsSessionRejection(statusCode) && TryRenew(settings, http) is not null;

    private static void TrySaveToken(HubSessionRenewal renewal, string token)
    {
        try
        {
            new SharedTokenFile().Save(new DeviceTokenRecord(
                token, renewal.StoreId, renewal.HubDeviceId, renewal.OwnerUserId));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            // The page still gets the working token for this session; only persistence failed.
        }
    }
}
