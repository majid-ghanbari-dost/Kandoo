using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Kandoo.Core;

/// <summary>Result of a version check. Carries no identifiers — only what the UI needs to show.</summary>
public sealed record AppUpdateInfo(
    bool IsUpdateAvailable,
    string CurrentVersion,
    string? LatestVersion,
    string? DownloadUrl,
    string? ReleaseNotesUrl,
    string StatusMessage);

/// <summary>
/// C-PLAT backlog item 4 — the version-check half of "version check + manual download link in
/// Settings (no tracking)". C-WIN-B already ships the manual link (Decision 75); this type answers
/// the question the user actually has: <i>am I behind?</i>
/// </summary>
/// <remarks>
/// The check is an anonymous GET of the public releases list. It sends no store id, session token,
/// device id, or usage data, opens no socket on its own (the caller passes the JSON in), and only
/// runs when the user presses the button. Everything here is pure so it can be unit tested.
/// </remarks>
public static class AppUpdateChecker
{
    public const string ReleasesApiUrl =
        "https://api.github.com/repos/majid-ghanbari-dost/Kandoo/releases?per_page=10";

    public const string ReleaseTagPrefix = "main-latest";
    public const string ReleasesPageUrl = "https://github.com/majid-ghanbari-dost/Kandoo/releases/tag/main-latest";

    /// <summary>
    /// Compares two dotted versions numerically, ignoring a <c>-prerelease</c> or <c>+build</c>
    /// suffix. Returns null when either side cannot be parsed, so the caller can say "unknown"
    /// instead of claiming the user is up to date.
    /// </summary>
    public static int? CompareVersions(string? left, string? right)
    {
        var a = ParseComponents(left);
        var b = ParseComponents(right);
        if (a is null || b is null)
        {
            return null;
        }

        var length = Math.Max(a.Length, b.Length);
        for (var i = 0; i < length; i++)
        {
            var x = i < a.Length ? a[i] : 0;
            var y = i < b.Length ? b[i] : 0;
            if (x != y)
            {
                return x < y ? -1 : 1;
            }
        }

        return 0;
    }

    private static int[]? ParseComponents(string? version)
    {
        if (string.IsNullOrWhiteSpace(version))
        {
            return null;
        }

        var head = version.Trim();
        var cut = head.IndexOfAny(new[] { '-', '+' });
        if (cut >= 0)
        {
            head = head[..cut];
        }

        var parts = head.Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            return null;
        }

        var result = new int[parts.Length];
        for (var i = 0; i < parts.Length; i++)
        {
            if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out var value))
            {
                return null;
            }

            result[i] = value;
        }

        return result;
    }

    /// <summary>
    /// Finds the newest published <c>main-latest</c> release and the asset that matches this
    /// platform (<c>.exe</c> on Windows, <c>.apk</c> on Android). Drafts and other tags are skipped.
    /// </summary>
    public static (string Tag, string? Version, string? DownloadUrl, string? NotesUrl)? FindLatestRelease(
        string? releasesJson,
        string preferredExtension = ".exe")
    {
        if (string.IsNullOrWhiteSpace(releasesJson))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(releasesJson);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            foreach (var release in document.RootElement.EnumerateArray())
            {
                if (release.TryGetProperty("draft", out var draft) && draft.ValueKind == JsonValueKind.True)
                {
                    continue;
                }

                var tag = release.TryGetProperty("tag_name", out var tagElement) ? tagElement.GetString() : null;
                if (string.IsNullOrWhiteSpace(tag) ||
                    !tag.StartsWith(ReleaseTagPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var notes = release.TryGetProperty("html_url", out var html) ? html.GetString() : null;

                string? preferred = null;
                string? fallback = null;
                if (release.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
                {
                    foreach (var asset in assets.EnumerateArray())
                    {
                        var name = asset.TryGetProperty("name", out var n) ? n.GetString() : null;
                        var url = asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() : null;
                        if (string.IsNullOrWhiteSpace(url))
                        {
                            continue;
                        }

                        fallback ??= url;
                        if (!string.IsNullOrWhiteSpace(name) &&
                            name.EndsWith(preferredExtension, StringComparison.OrdinalIgnoreCase) &&
                            preferred is null)
                        {
                            preferred = url;
                        }
                    }
                }

                // 'name' is already used for the asset loop above; a second declaration of it in
                // this scope is a compile error, not a warning.
                var releaseName = release.TryGetProperty("name", out var nameElement) ? nameElement.GetString() : null;
                var body = release.TryGetProperty("body", out var bodyElement) ? bodyElement.GetString() : null;
                // The version must describe the asset this platform will actually download.
                // The release lists the installer and the APK with independent run counters
                // (1.1.0.<CI run> vs 1.1.0.<Kandoo App run>), so taking the first stamp in the
                // body told an Android user about the installer's build and produced a permanent
                // phantom update. Prefer the stamp written next to the matched asset.
                var matchedAsset = preferred is null
                    ? null
                    : AssetNameForUrl(release, preferred);
                var version = ExtractVersionFromTag(tag)
                    ?? ExtractVersionFromNotes(releaseName, body, matchedAsset);

                return (tag, version, preferred ?? fallback, notes);
            }

            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Finds a version the release itself advertises when its tag does not carry one.
    /// </summary>
    /// <remarks>
    /// Q-REVIEW-PR60 finding 1: the published tag is the bare <c>main-latest</c> (it must stay
    /// fixed so the download link in <c>docs/STATUS.md</c> never changes), so the tag alone can
    /// never say which build it holds. The publish step now writes <c>version=1.1.0.&lt;run&gt;</c>
    /// into the release notes; this reads that, and falls back to a plain dotted version in the
    /// release name for a release published before the stamp existed.
    /// </remarks>
    public static string? ExtractVersionFromNotes(string? releaseName, string? releaseBody, string? assetName = null)
    {
        // A release can carry several assets, each built by a different workflow run, so each
        // gets its own stamp. When we know which asset the user will download, its stamp is the
        // only correct answer: the others describe a different product's build.
        if (!string.IsNullOrWhiteSpace(assetName) && !string.IsNullOrWhiteSpace(releaseBody))
        {
            var forAsset = Regex.Match(
                releaseBody,
                Regex.Escape(assetName) + @"\W{0,8}version\s*=\s*(\d+(?:\.\d+)+)",
                RegexOptions.IgnoreCase);
            if (forAsset.Success)
            {
                return forAsset.Groups[1].Value;
            }
        }

        foreach (var text in new[] { releaseBody, releaseName })
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                continue;
            }

            // Prefer the explicit stamp the publish step writes. When we are looking for a
            // particular asset, a stamp that sits on another asset's bullet is NOT an answer:
            // after a partial publish (the APK has not been rebuilt yet) the body can hold only
            // the installer's line, and returning it would tell an Android user about the
            // installer's build -- the same phantom update this method was fixed to stop, just
            // through a narrower door (Q-REVIEW-PR98 note 1).
            var stamped = Regex.Match(text, @"\bversion\s*=\s*(\d+(?:\.\d+)+)", RegexOptions.IgnoreCase);
            if (stamped.Success)
            {
                var owner = OwningAssetName(text);
                if (string.IsNullOrWhiteSpace(assetName) ||
                    string.IsNullOrWhiteSpace(owner) ||
                    string.Equals(owner, assetName, StringComparison.OrdinalIgnoreCase))
                {
                    return stamped.Groups[1].Value;
                }

                // A stamp belonging to a different asset: keep looking rather than guessing.
                continue;
            }

            // Then any bare dotted version, so a release published (or renamed) before the stamp
            // existed still answers instead of falling back to "cannot compare".
            var bare = Regex.Match(text, @"\b(\d+\.\d+(?:\.\d+)+)\b");
            if (bare.Success)
            {
                return bare.Groups[1].Value;
            }
        }

        return null;
    }

    /// <summary>
    /// The asset a release-notes bullet names, e.g. <c>- **Kandoo-Setup-x64.exe**: version=...</c>
    /// yields <c>Kandoo-Setup-x64.exe</c>. Returns null when the stamped line names no asset.
    /// </summary>
    private static string? OwningAssetName(string text)
    {
        var line = Regex.Match(text, @"[^\r\n]*\bversion\s*=\s*\d+(?:\.\d+)+", RegexOptions.IgnoreCase);
        var source = line.Success ? line.Value : text;
        var named = Regex.Match(source, @"\*\*([^*]+\.[A-Za-z0-9]{2,6})\*\*");
        return named.Success ? named.Groups[1].Value.Trim() : null;
    }

    /// <summary>
    /// Finds the file name of the asset whose download URL we chose, so the version stamp can be
    /// read from that asset's line instead of another platform's.
    /// </summary>
    private static string? AssetNameForUrl(System.Text.Json.JsonElement release, string url)
    {
        if (!release.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (var asset in assets.EnumerateArray())
        {
            var candidate = asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() : null;
            if (string.Equals(candidate, url, StringComparison.Ordinal))
            {
                return asset.TryGetProperty("name", out var n) ? n.GetString() : null;
            }
        }

        return null;
    }

    /// <summary>Pulls the dotted version out of a tag such as <c>main-latest-1.0.0.4</c>.</summary>
    public static string? ExtractVersionFromTag(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag))
        {
            return null;
        }

        var text = tag.Trim();
        if (text.StartsWith(ReleaseTagPrefix, StringComparison.OrdinalIgnoreCase))
        {
            text = text[ReleaseTagPrefix.Length..].TrimStart('-', '_', 'v', 'V', ' ');
        }

        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    /// <summary>
    /// Combines the running version with the newest published release. Never throws and never
    /// claims "up to date" when it does not actually know.
    /// </summary>
    public static AppUpdateInfo Evaluate(
        string? currentVersion,
        string? releasesJson,
        string preferredExtension = ".exe")
    {
        var current = string.IsNullOrWhiteSpace(currentVersion) ? "نامشخص" : currentVersion.Trim();
        var latest = FindLatestRelease(releasesJson, preferredExtension);

        if (latest is null)
        {
            return new AppUpdateInfo(
                IsUpdateAvailable: false,
                CurrentVersion: current,
                LatestVersion: null,
                DownloadUrl: null,
                ReleaseNotesUrl: ReleasesPageUrl,
                StatusMessage: "نسخه منتشرشده‌ای برای مقایسه پیدا نشد.");
        }

        var (tag, version, downloadUrl, notesUrl) = latest.Value;
        var comparison = CompareVersions(version, currentVersion);

        if (comparison is null)
        {
            return new AppUpdateInfo(
                IsUpdateAvailable: false,
                CurrentVersion: current,
                LatestVersion: version ?? tag,
                DownloadUrl: downloadUrl,
                ReleaseNotesUrl: notesUrl ?? ReleasesPageUrl,
                StatusMessage: "نسخه فعلی قابل مقایسه نیست؛ از دکمهٔ دانلود استفاده کنید.");
        }

        if (comparison > 0)
        {
            return new AppUpdateInfo(
                IsUpdateAvailable: true,
                CurrentVersion: current,
                LatestVersion: version ?? tag,
                DownloadUrl: downloadUrl,
                ReleaseNotesUrl: notesUrl ?? ReleasesPageUrl,
                StatusMessage: $"نسخه جدید {version ?? tag} موجود است.");
        }

        return new AppUpdateInfo(
            IsUpdateAvailable: false,
            CurrentVersion: current,
            LatestVersion: version ?? tag,
            DownloadUrl: downloadUrl,
            ReleaseNotesUrl: notesUrl ?? ReleasesPageUrl,
            StatusMessage: "این نسخه به‌روز است.");
    }
}
