using Kandoo.Core;
using Xunit;

namespace Kandoo.Core.Tests;

/// <summary>
/// C-PLAT item 4 — version check. Pure logic only; no network calls. The JSON mirrors the
/// GitHub payload shape the release workflow produces (tag_name, draft, assets[]).
/// </summary>
public sealed class AppUpdateCheckerTests
{
    private const string ReleasesJson = """
    [
      {
        "tag_name": "main-latest-1.0.0.5",
        "draft": false,
        "prerelease": true,
        "html_url": "https://github.com/majid-ghanbari-dost/Kandoo/releases/tag/main-latest-1.0.0.5",
        "assets": [
          {
            "name": "kandoo-app-android-release.apk",
            "browser_download_url": "https://github.com/majid-ghanbari-dost/Kandoo/releases/download/main-latest-1.0.0.5/kandoo-app-android-release.apk"
          },
          {
            "name": "Kandoo-Setup-x64.exe",
            "browser_download_url": "https://github.com/majid-ghanbari-dost/Kandoo/releases/download/main-latest-1.0.0.5/Kandoo-Setup-x64.exe"
          }
        ]
      }
    ]
    """;

    [Theory]
    [InlineData("1.0.0", "1.0.1", -1)]
    [InlineData("1.0.0.5", "1.0.0.4", 1)]
    [InlineData("1.0.0", "1.0", 0)]
    [InlineData("1.0.0", "1.0.0.0", 0)]
    [InlineData("1.2", "1.10", -1)]
    public void CompareVersions_orders_numerically_not_alphabetically(string left, string right, int expected)
    {
        Assert.Equal(expected, AppUpdateChecker.CompareVersions(left, right));
    }

    [Fact]
    public void CompareVersions_returns_null_when_unparseable()
    {
        Assert.Null(AppUpdateChecker.CompareVersions("abc", "1.0.0"));
        Assert.Null(AppUpdateChecker.CompareVersions("1.0.0", null));
    }

    [Fact]
    public void CompareVersions_ignores_a_prerelease_suffix()
    {
        Assert.Equal(0, AppUpdateChecker.CompareVersions("1.0.0-beta+abc123", "1.0.0"));
    }

    [Theory]
    [InlineData("main-latest-1.0.0.5", "1.0.0.5")]
    [InlineData("main-latest", null)]
    public void ExtractVersionFromTag_reads_the_dotted_version(string tag, string? expected)
    {
        Assert.Equal(expected, AppUpdateChecker.ExtractVersionFromTag(tag));
    }

    // ---- Q-REVIEW-PR60 finding 1: the tag is a fixed name, so the version must come from notes ----

    [Theory]
    [InlineData("version=1.1.0.412", "1.1.0.412")]
    [InlineData("Kandoo installer built from main at abc1234. version=1.1.0.7 — moving build", "1.1.0.7")]
    [InlineData("Version = 2.0.1", "2.0.1")]
    public void ExtractVersionFromNotes_reads_the_publish_stamp(string body, string expected)
    {
        Assert.Equal(expected, AppUpdateChecker.ExtractVersionFromNotes(null, body));
    }

    [Theory]
    [InlineData("Kandoo installer built from main at abc1234", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void ExtractVersionFromNotes_returns_null_when_there_is_no_stamp(string? body, string? expected)
    {
        Assert.Equal(expected, AppUpdateChecker.ExtractVersionFromNotes(null, body));
    }

    [Fact]
    public void ExtractVersionFromNotes_falls_back_to_the_release_name()
    {
        // A release named after its version, published before the notes stamp existed.
        Assert.Equal("1.1.0", AppUpdateChecker.ExtractVersionFromNotes("Kandoo 1.1.0", "no stamp here"));
    }

    [Fact]
    public void FindLatestRelease_uses_the_notes_stamp_when_the_tag_is_the_bare_name()
    {
        // This is the release the workflows actually publish: tag 'main-latest', version in notes.
        const string json = """
        [
          {
            "tag_name": "main-latest",
            "name": "Kandoo main-latest",
            "draft": false,
            "body": "version=1.1.0.412\n\nKandoo installer built from main at abc1234.",
            "html_url": "https://github.com/majid-ghanbari-dost/Kandoo/releases/tag/main-latest",
            "assets": [
              { "name": "Kandoo-Setup-x64.exe",
                "browser_download_url": "https://github.com/majid-ghanbari-dost/Kandoo/releases/download/main-latest/Kandoo-Setup-x64.exe" }
            ]
          }
        ]
        """;

        var found = AppUpdateChecker.FindLatestRelease(json);

        Assert.NotNull(found);
        Assert.Equal("1.1.0.412", found!.Value.Version);
    }

    [Fact]
    public void A_bare_tag_release_now_produces_a_real_answer_instead_of_cannot_compare()
    {
        const string json = """
        [
          {
            "tag_name": "main-latest",
            "draft": false,
            "body": "version=1.1.0.412\n\nmoving build",
            "assets": [
              { "name": "Kandoo-Setup-x64.exe", "browser_download_url": "https://example.invalid/setup.exe" }
            ]
          }
        ]
        """;

        // Running 1.1.0.400 behind a published 1.1.0.412: the user must be told there is an update.
        var info = AppUpdateChecker.Evaluate("1.1.0.400", json);

        Assert.True(info.IsUpdateAvailable);
        Assert.Equal("1.1.0.412", info.LatestVersion);
        Assert.DoesNotContain("قابل مقایسه نیست", info.StatusMessage);
    }

    [Fact]
    public void A_bare_tag_release_with_no_stamp_still_says_it_cannot_compare()
    {
        const string json = """
        [
          { "tag_name": "main-latest", "draft": false, "body": "moving build", "assets": [] }
        ]
        """;

        var info = AppUpdateChecker.Evaluate("1.1.0.400", json);

        Assert.False(info.IsUpdateAvailable);
        Assert.Contains("قابل مقایسه نیست", info.StatusMessage);
    }

    [Fact]
    public void FindLatestRelease_prefers_the_windows_installer()
    {
        var found = AppUpdateChecker.FindLatestRelease(ReleasesJson);

        Assert.NotNull(found);
        Assert.Equal("main-latest-1.0.0.5", found!.Value.Tag);
        Assert.Equal("1.0.0.5", found.Value.Version);
        Assert.EndsWith("Kandoo-Setup-x64.exe", found.Value.DownloadUrl);
    }

    [Fact]
    public void FindLatestRelease_prefers_the_apk_when_asked_for_android()
    {
        var found = AppUpdateChecker.FindLatestRelease(ReleasesJson, ".apk");

        Assert.NotNull(found);
        Assert.EndsWith("kandoo-app-android-release.apk", found!.Value.DownloadUrl);
    }

    [Fact]
    public void FindLatestRelease_ignores_drafts_and_other_tags()
    {
        const string json = """
        [
          { "tag_name": "w11-C-63", "draft": false, "assets": [] },
          { "tag_name": "main-latest-9.9.9", "draft": true, "assets": [] }
        ]
        """;

        Assert.Null(AppUpdateChecker.FindLatestRelease(json));
    }

    [Fact]
    public void FindLatestRelease_tolerates_malformed_json()
    {
        Assert.Null(AppUpdateChecker.FindLatestRelease("{not json"));
        Assert.Null(AppUpdateChecker.FindLatestRelease(""));
        Assert.Null(AppUpdateChecker.FindLatestRelease(null));
    }

    [Fact]
    public void Evaluate_reports_an_available_update()
    {
        var info = AppUpdateChecker.Evaluate("1.0.0.4", ReleasesJson);

        Assert.True(info.IsUpdateAvailable);
        Assert.Equal("1.0.0.5", info.LatestVersion);
        Assert.Contains("Kandoo-Setup-x64.exe", info.DownloadUrl);
    }

    [Fact]
    public void Evaluate_honours_the_requested_platform_asset()
    {
        var info = AppUpdateChecker.Evaluate("1.0.0.4", ReleasesJson, ".apk");

        Assert.True(info.IsUpdateAvailable);
        Assert.EndsWith("kandoo-app-android-release.apk", info.DownloadUrl);
    }

    [Fact]
    public void Evaluate_reports_up_to_date()
    {
        var info = AppUpdateChecker.Evaluate("1.0.0.5", ReleasesJson);

        Assert.False(info.IsUpdateAvailable);
        Assert.Equal("این نسخه به‌روز است.", info.StatusMessage);
    }

    [Fact]
    public void Evaluate_is_graceful_when_no_release_exists()
    {
        var info = AppUpdateChecker.Evaluate("1.0.0.5", "[]");

        Assert.False(info.IsUpdateAvailable);
        Assert.Null(info.LatestVersion);
        // The user is still offered the releases page rather than a dead end.
        Assert.Equal(AppUpdateChecker.ReleasesPageUrl, info.ReleaseNotesUrl);
    }

    [Fact]
    public void Evaluate_never_claims_up_to_date_when_it_cannot_compare()
    {
        var info = AppUpdateChecker.Evaluate(null, ReleasesJson);

        Assert.False(info.IsUpdateAvailable);
        Assert.NotEqual("این نسخه به‌روز است.", info.StatusMessage);
        Assert.NotNull(info.DownloadUrl);
    }

    /// <summary>
    /// Item 4 requires "no tracking". The lookup must be a plain anonymous GET of a public list:
    /// no query string to carry parameters, no token, nothing about the store.
    /// </summary>
    [Fact]
    public void The_lookup_url_carries_no_user_data()
    {
        // "No tracking" means the request cannot describe this user. The URL may carry
        // pagination only; any other parameter would be a channel for store/device data.
        Assert.StartsWith("https://api.github.com/repos/", AppUpdateChecker.ReleasesApiUrl);

        var query = new Uri(AppUpdateChecker.ReleasesApiUrl).Query.TrimStart('?');
        Assert.Equal("per_page=10", query);

        foreach (var forbidden in new[] { "token", "store", "device", "session", "phone", "machine", "user" })
        {
            Assert.DoesNotContain(forbidden, AppUpdateChecker.ReleasesApiUrl, StringComparison.OrdinalIgnoreCase);
        }
    }
}
