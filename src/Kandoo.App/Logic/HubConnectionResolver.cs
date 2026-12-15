using System.Globalization;
using System.Text;

namespace Kandoo.App;

/// <summary>
/// Resolves Hub connection settings across pages by combining caller-provided settings
/// with the persisted shared token file (<c>kandoo.device-token.v1.json</c>) and the
/// local Hub URL file (<c>kandoo.hub-url.v1.txt</c>) written by First-Run Setup.
/// </summary>
public static class HubConnectionResolver
{
    public const string HubUrlFileName = "kandoo.hub-url.v1.txt";

    /// <summary>
    /// Owner bootstrap proof, written during First-Run Setup. M-025: the proof must outlive the
    /// setup wizard, because the supervisor starts the Hub on later launches and the session
    /// issued during setup is bound to this proof.
    /// </summary>
    public const string HubBootstrapProofFileName = "kandoo.hub-bootstrap-proof.v1.txt";

    /// <summary>
    /// Writes the bootstrap proof for later launches. Owner-private file next to the Hub URL.
    /// </summary>
    public static void SaveBootstrapProof(string bootstrapProof, string? localAppDataFolder = null)
    {
        if (string.IsNullOrWhiteSpace(bootstrapProof))
        {
            throw new ArgumentException("A bootstrap proof is required.", nameof(bootstrapProof));
        }

        var folder = string.IsNullOrWhiteSpace(localAppDataFolder)
            ? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
            : localAppDataFolder;
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, HubBootstrapProofFileName), bootstrapProof.Trim());
    }

    /// <summary>
    /// Reads the proof saved by an earlier setup attempt, or null when none exists. First-Run
    /// Setup reuses it instead of minting a new one per attempt: a Hub that is already running
    /// keeps the proof from ITS start environment, and retrying with a different proof is an
    /// automatic 403 OWNER_BOOTSTRAP_INVALID (the 2a52f16 evidence run failed exactly this way).
    /// </summary>
    public static string? LoadBootstrapProof(string? localAppDataFolder = null)
    {
        try
        {
            var folder = string.IsNullOrWhiteSpace(localAppDataFolder)
                ? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
                : localAppDataFolder;
            var path = Path.Combine(folder, HubBootstrapProofFileName);
            if (!File.Exists(path))
            {
                return null;
            }

            var proof = File.ReadAllText(path).Trim();
            return string.IsNullOrWhiteSpace(proof) ? null : proof;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static HubConnectionSettings? Resolve(
        HubConnectionSettings? provided = null,
        string? localAppDataFolder = null)
    {
        var folder = string.IsNullOrWhiteSpace(localAppDataFolder)
            ? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
            : localAppDataFolder;

        // Refresh in the background before the short-lived session expires. The HTTP handler
        // below also retries one 401, covering pages that stay open after their settings snapshot.
        if (Kandoo.App.Logic.OwnerSessionRenewal.IsDue(folder))
        {
            _ = Task.Run(() => Kandoo.App.Logic.OwnerSessionRenewal.RenewIfDue(folder));
        }

        var baseUrl = provided?.BaseUrl?.Trim();
        var storeId = provided?.StoreId ?? Guid.Empty;
        var sessionToken = provided?.SessionToken?.Trim();

        // A page may hold a local address captured before the supervisor restarted on a
        // fallback port. Re-read the saved local address on each resolution; never replace
        // an explicitly configured LAN/remote endpoint with an unrelated local one.
        var savedUrl = LoadHubBaseUrl(folder);
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            baseUrl = savedUrl;
        }
        else if (Kandoo.App.Logic.HubPorts.TryParseStoredPort(baseUrl, out _) &&
                 Kandoo.App.Logic.HubPorts.TryParseStoredPort(savedUrl, out _))
        {
            baseUrl = savedUrl;
        }

        if (storeId == Guid.Empty || string.IsNullOrWhiteSpace(sessionToken))
        {
            var tokenRecord = TryLoadToken(folder);
            if (tokenRecord is not null)
            {
                if (storeId == Guid.Empty)
                {
                    storeId = tokenRecord.StoreId;
                }

                if (string.IsNullOrWhiteSpace(sessionToken))
                {
                    sessionToken = tokenRecord.Token;
                }
            }
        }

        if (string.IsNullOrWhiteSpace(baseUrl) ||
            !Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
            storeId == Guid.Empty ||
            string.IsNullOrWhiteSpace(sessionToken))
        {
            return null;
        }

        return new HubConnectionSettings(uri.AbsoluteUri.TrimEnd('/'), storeId, sessionToken);
    }

    public static string? LoadHubBaseUrl(string? localAppDataFolder = null)
    {
        var folder = string.IsNullOrWhiteSpace(localAppDataFolder)
            ? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
            : localAppDataFolder;

        if (string.IsNullOrWhiteSpace(folder))
        {
            return null;
        }

        var path = Path.Combine(folder, HubUrlFileName);
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            var text = File.ReadAllText(path).Trim();
            return Uri.TryCreate(text, UriKind.Absolute, out var uri) &&
                   (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
                ? uri.AbsoluteUri.TrimEnd('/')
                : null;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static string NormalizeAsciiDigits(string? input)
    {
        if (string.IsNullOrEmpty(input))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(input.Length);
        foreach (var ch in input)
        {
            if (ch is >= '۰' and <= '۹')
            {
                builder.Append((char)('0' + (ch - '۰')));
            }
            else if (ch is >= '٠' and <= '٩')
            {
                builder.Append((char)('0' + (ch - '٠')));
            }
            else if (ch is '−' or '–' or '—')
            {
                builder.Append('-');
            }
            else if (ch is '٬' or ',' or '،')
            {
                // Strip thousand separators when normalizing numeric text.
            }
            else if (ch is '\u200E' or '\u200F' or '\u200C')
            {
                // Strip directional / ZWNJ marks around signed Persian numbers (e.g. "‎−۲").
            }
            else
            {
                builder.Append(ch);
            }
        }

        return builder.ToString().Trim();
    }

    public static string NormalizeSearchDigits(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(input.Length);
        foreach (var ch in input.Trim())
        {
            if (ch is >= '۰' and <= '۹')
            {
                builder.Append((char)('0' + (ch - '۰')));
            }
            else if (ch is >= '٠' and <= '٩')
            {
                builder.Append((char)('0' + (ch - '٠')));
            }
            else if (ch == 'ي')
            {
                builder.Append('ی');
            }
            else if (ch == 'ك')
            {
                builder.Append('ک');
            }
            else
            {
                builder.Append(char.ToLowerInvariant(ch));
            }
        }

        return builder.ToString();
    }

    public static string FormatQuantityMillis(long? stockMillis)
    {
        if (stockMillis is not long millis)
        {
            return "—";
        }

        return FormatStockMillis(millis);
    }

    public static string FormatStockMillis(long millis)
    {
        if (millis % 1000 == 0)
        {
            return (millis / 1000).ToString("N0", CultureInfo.InvariantCulture);
        }

        var exact = millis / 1000m;
        return exact.ToString("0.###", CultureInfo.InvariantCulture);
    }

    public static string FormatSignedStockDelta(long deltaMillis)
    {
        var prefix = deltaMillis > 0 ? "+" : string.Empty;
        return prefix + FormatStockMillis(deltaMillis);
    }

    public static void SaveHubBaseUrl(string baseUrl, string? localAppDataFolder = null)
    {
        if (!Uri.TryCreate(baseUrl?.Trim(), UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException("A valid http/https Hub URL is required.", nameof(baseUrl));
        }

        var folder = string.IsNullOrWhiteSpace(localAppDataFolder)
            ? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
            : localAppDataFolder;
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, HubUrlFileName), uri.AbsoluteUri.TrimEnd('/'));
    }

    private static DeviceTokenRecord? TryLoadToken(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder))
        {
            return null;
        }

        try
        {
            return new SharedTokenFile(folder).Load();
        }
        catch (Exception)
        {
            return null;
        }
    }
}
