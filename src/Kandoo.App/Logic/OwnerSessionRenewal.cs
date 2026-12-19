using System.Text;
using System.Text.Json;

namespace Kandoo.App.Logic;

/// <summary>
/// PO-09: refresh owner credentials proactively and retry a single owner request after 401.
/// The observed client-side failure window is about 15 minutes; renew after five minutes so
/// a short-lived Hub session cannot expire while an operator is working.
///
/// PO 2026-12-16 (diagnostic report, HTTP 401 after one close/reopen): a renewal that the Hub
/// REFUSES (the running Hub holds no proof, or another one) used to end the story: every request
/// stayed 401 until the owner reinstalled the app. <see cref="RenewWithRecoveryAsync"/> now heals
/// that case on the local machine: it restarts the app's own Hub with the saved (or a new) proof
/// and renews again.
/// </summary>
public static class OwnerSessionRenewal
{
    public const string TokenFileName = "kandoo.device-token.v1.json";

    /// <summary>Refresh well before the shortest observed owner-session expiry.</summary>
    public static readonly TimeSpan RenewAfter = TimeSpan.FromMinutes(5);

    /// <summary>A failed attempt is not repeated more often than this.</summary>
    public static readonly TimeSpan RetryEvery = TimeSpan.FromSeconds(60);

    /// <summary>The local Hub is not restarted more often than this by the recovery path.</summary>
    public static readonly TimeSpan RecoverEvery = TimeSpan.FromSeconds(30);

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(8) };
    private static readonly object Gate = new();
    private static readonly SemaphoreSlim RenewalGate = new(1, 1);
    private static readonly SemaphoreSlim RecoveryGate = new(1, 1);
    private static DateTime _lastAttemptUtc = DateTime.MinValue;
    private static DateTime _lastRecoveryUtc = DateTime.MinValue;

    public static bool IsDue(string? localAppDataFolder = null, DateTime? nowUtc = null)
    {
        var path = Path.Combine(ResolveFolder(localAppDataFolder), TokenFileName);
        try
        {
            if (!File.Exists(path))
            {
                return false;
            }

            return (nowUtc ?? DateTime.UtcNow) - File.GetLastWriteTimeUtc(path) >= RenewAfter;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Renews when due (or always when <paramref name="force"/>). Never throws.</summary>
    public static void RenewIfDue(string? localAppDataFolder = null, bool force = false)
    {
        lock (Gate)
        {
            var now = DateTime.UtcNow;
            if (now - _lastAttemptUtc < RetryEvery)
            {
                return;
            }

            if (!force && !IsDue(localAppDataFolder, now))
            {
                return;
            }

            _lastAttemptUtc = now;
        }

        try
        {
            TryRenewAsync(localAppDataFolder).GetAwaiter().GetResult();
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or
            IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            System.Diagnostics.Debug.WriteLine("OwnerSessionRenewal failed: " + exception.Message);
        }
    }

    /// <summary>Asks the Hub for a fresh owner session and saves it. False when nothing changed.</summary>
    public static async Task<bool> TryRenewAsync(
        string? localAppDataFolder = null, CancellationToken cancellationToken = default)
    {
        await RenewalGate.WaitAsync(cancellationToken);
        try
        {
        var folder = ResolveFolder(localAppDataFolder);
        var tokenFile = new SharedTokenFile(folder);
        var record = tokenFile.Load();
        var proof = HubConnectionResolver.LoadBootstrapProof(folder);
        var baseUrl = HubConnectionResolver.LoadHubBaseUrl(folder);
        if (record is null || string.IsNullOrWhiteSpace(proof) || string.IsNullOrWhiteSpace(baseUrl))
        {
            return false;
        }

        using var request = new HttpRequestMessage(
            HttpMethod.Post, $"{baseUrl.TrimEnd('/')}/v1/stores/{record.StoreId:D}/owner-sessions/renew");
        request.Content = new StringContent(
            JsonSerializer.Serialize(new { bootstrap_proof = proof }), Encoding.UTF8, "application/json");
        using var response = await Http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return false;
        }

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        if (!document.RootElement.TryGetProperty("session_token", out var tokenElement) ||
            tokenElement.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        var token = tokenElement.GetString();
        if (string.IsNullOrWhiteSpace(token))
        {
            return false;
        }

        tokenFile.Save(new DeviceTokenRecord(token, record.StoreId));
        return true;
        }
        finally
        {
            RenewalGate.Release();
        }
    }

    /// <summary>
    /// The production path after a 401: renew; when the Hub refuses (no proof, wrong proof, or the
    /// Hub is gone), restart the app's own local Hub with the saved proof (a new one is minted when
    /// the file is missing) and renew once more. Only a LOCAL Hub is ever restarted. Never throws.
    /// </summary>
    public static async Task<bool> RenewWithRecoveryAsync(
        string? localAppDataFolder = null, CancellationToken cancellationToken = default)
    {
        try
        {
            if (await TryRenewAsync(localAppDataFolder, cancellationToken))
            {
                return true;
            }
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or
            IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
        }

        return await RecoverHubAndRenewAsync(localAppDataFolder, cancellationToken);
    }

    private static async Task<bool> RecoverHubAndRenewAsync(
        string? localAppDataFolder, CancellationToken cancellationToken)
    {
        if (!await RecoveryGate.WaitAsync(0, cancellationToken))
        {
            return false;
        }

        try
        {
            var now = DateTime.UtcNow;
            if (now - _lastRecoveryUtc < RecoverEvery)
            {
                return false;
            }

            _lastRecoveryUtc = now;
            var folder = ResolveFolder(localAppDataFolder);
            var baseUrl = HubConnectionResolver.LoadHubBaseUrl(folder);
            if (!HubPorts.TryParseStoredPort(baseUrl, out _) || new SharedTokenFile(folder).Load() is null)
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(HubConnectionResolver.LoadBootstrapProof(folder)))
            {
                HubConnectionResolver.SaveBootstrapProof(Guid.NewGuid().ToString("D"), folder);
            }

            var restarted = await Task.Run(
                () => HubSupervisor.Shared.EnsureStartedWithCurrentProof(baseUrl),
                cancellationToken);
            if (restarted is null)
            {
                return false;
            }

            return await TryRenewAsync(folder, cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or
            IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or
            ArgumentException)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                throw;
            }

            System.Diagnostics.Debug.WriteLine("OwnerSessionRenewal recovery failed: " + exception.Message);
            return false;
        }
        finally
        {
            RecoveryGate.Release();
        }
    }

    private static string ResolveFolder(string? folder) =>
        string.IsNullOrWhiteSpace(folder)
            ? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
            : folder;
}
