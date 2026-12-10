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

    // ---- Each asset carries its OWN run counter, so the version must come from that asset ----
    // This is the real body of the live main-latest release (fetched 2026-11-30). The installer is
    // built by CI run 989 and the APK by Kandoo App run 556; a check that reads the first stamp
    // tells an Android user about the installer's build and reports an update that never ends.

    private const string TwoAssetReleasesJson = """
    [
      {
        "tag_name": "main-latest",
        "name": "Kandoo — latest main build",
        "draft": false,
        "body": "Kandoo — latest main build (unsigned moving build, not a released version).\n\n- **Kandoo-Setup-x64.exe**: version=1.1.0.989\n- **kandoo-app-android-release.apk**: version=1.1.0.556\n\nKandoo Android build from main at c0ffba9 (run 556). Debug-signed store candidate for the pilot, not a Play upload.",
        "html_url": "https://github.com/majid-ghanbari-dost/Kandoo/releases/tag/main-latest",
        "assets": [
          {
            "name": "Kandoo-Setup-x64.exe",
            "browser_download_url": "https://github.com/majid-ghanbari-dost/Kandoo/releases/download/main-latest/Kandoo-Setup-x64.exe"
          },
          {
            "name": "kandoo-app-android-release.apk",
            "browser_download_url": "https://github.com/majid-ghanbari-dost/Kandoo/releases/download/main-latest/kandoo-app-android-release.apk"
          }
        ]
      }
    ]
    """;

    // The live body's asset ORDER is not stable: on 2026-11-30 the APK was listed FIRST and the
    // installer second, the reverse of the body this fix was written against. A first-stamp reader
    // would have reported the APK's build as the available installer version. Pinning the reversed
    // order stops the fix from depending on which workflow happened to publish last.
    private const string ReversedOrderReleasesJson = """
    [
      {
        "tag_name": "main-latest",
        "name": "Kandoo — latest main build",
        "draft": false,
        "body": "Kandoo — latest main build (unsigned moving build, not a released version).\n\n- **kandoo-app-android-release.apk**: version=1.1.0.586\n- **Kandoo-Setup-x64.exe**: version=1.1.0.1037\n\nKandoo installer built from main at 8742785 (run 1037).",
        "assets": [
          {
            "name": "kandoo-app-android-release.apk",
            "browser_download_url": "https://github.com/majid-ghanbari-dost/Kandoo/releases/download/main-latest/kandoo-app-android-release.apk"
          },
          {
            "name": "Kandoo-Setup-x64.exe",
            "browser_download_url": "https://github.com/majid-ghanbari-dost/Kandoo/releases/download/main-latest/Kandoo-Setup-x64.exe"
          }
        ]
      }
    ]
    """;

    [Fact]
    public void Reversed_asset_order_does_not_affect_the_installers_version()
    {
        var found = AppUpdateChecker.FindLatestRelease(ReversedOrderReleasesJson, ".exe");

        // A first-stamp reader would answer 1.1.0.586 here and offer an "update" to the APK's build.
        Assert.Equal("1.1.0.1037", found!.Value.Version);
    }

    [Fact]
    public void Reversed_asset_order_does_not_affect_the_apks_version()
    {
        var found = AppUpdateChecker.FindLatestRelease(ReversedOrderReleasesJson, ".apk");

        Assert.Equal("1.1.0.586", found!.Value.Version);
    }

    // ---- The installed version must be comparable with the released stamp ----
    // The published stamp is '1.1.0.<workflow run>' -- only the FOURTH component varies. An app
    // built with the static '1.1.0' compared against '1.1.0.1053' always loses, so every installed
    // build was told an update exists, forever. Found by sanity-checking against the live release
    // (2026-11-30): installer stamp 1.1.0.1053, APK 1.1.0.597, app version 1.1.0.

    [Fact]
    public void The_published_stamp_shape_is_only_comparable_if_the_app_is_stamped_too()
    {
        // What the workflows publish, and what the app reported before this fix.
        Assert.Equal(1, AppUpdateChecker.CompareVersions("1.1.0.1053", "1.1.0"));

        // Once the app carries the same shape, a build at the published number is up to date...
        Assert.Equal(0, AppUpdateChecker.CompareVersions("1.1.0.1053", "1.1.0.1053"));

        // ...one run behind is an update...
        Assert.Equal(1, AppUpdateChecker.CompareVersions("1.1.0.1053", "1.1.0.1052"));

        // ...and it moves the OTHER way for a newer installed build, so "update" is not hardcoded.
        Assert.Equal(-1, AppUpdateChecker.CompareVersions("1.1.0.1053", "1.1.0.1054"));
    }

    [Fact]
    public void An_app_stamped_with_the_published_run_number_reports_up_to_date()
    {
        // The end-to-end shape of the fix: the release says 1.1.0.1037 for the installer, and the
        // installer built by that run reports 1.1.0.1037 as its own version.
        var info = AppUpdateChecker.Evaluate("1.1.0.1037", ReversedOrderReleasesJson, ".exe");

        Assert.False(info.IsUpdateAvailable);
        Assert.Equal("این نسخه به‌روز است.", info.StatusMessage);
    }

    [Fact]
    public void A_windows_build_is_never_offered_the_apks_version_as_an_update()
    {
        var info = AppUpdateChecker.Evaluate("1.1.0.1037", ReversedOrderReleasesJson, ".exe");

        Assert.False(info.IsUpdateAvailable);
        Assert.Equal("1.1.0.1037", info.LatestVersion);
    }

    [Fact]
    public void FindLatestRelease_reads_the_windows_installers_own_version()
    {
        var found = AppUpdateChecker.FindLatestRelease(TwoAssetReleasesJson, ".exe");

        Assert.NotNull(found);
        Assert.Equal("1.1.0.989", found!.Value.Version);
        Assert.EndsWith("Kandoo-Setup-x64.exe", found.Value.DownloadUrl);
    }

    [Fact]
    public void FindLatestRelease_reads_the_apks_own_version_not_the_installers()
    {
        var found = AppUpdateChecker.FindLatestRelease(TwoAssetReleasesJson, ".apk");

        Assert.NotNull(found);
        Assert.Equal("1.1.0.556", found!.Value.Version);
        Assert.EndsWith("kandoo-app-android-release.apk", found.Value.DownloadUrl);
    }

    [Fact]
    public void An_android_build_at_its_own_version_is_not_offered_a_phantom_update()
    {
        // Before the fix, .apk reported 1.1.0.989 (the installer's build), so an APK at 1.1.0.556
        // was told it was out of date on every single check, forever.
        var info = AppUpdateChecker.Evaluate("1.1.0.556", TwoAssetReleasesJson, ".apk");

        Assert.Equal("1.1.0.556", info.LatestVersion);
        Assert.False(info.IsUpdateAvailable);
    }

    [Fact]
    public void An_android_build_behind_its_own_asset_is_still_told_to_update()
    {
        var info = AppUpdateChecker.Evaluate("1.1.0.555", TwoAssetReleasesJson, ".apk");

        Assert.True(info.IsUpdateAvailable);
        Assert.Equal("1.1.0.556", info.LatestVersion);
    }

    [Fact]
    public void The_windows_build_is_compared_against_the_installers_own_version()
    {
        var upToDate = AppUpdateChecker.Evaluate("1.1.0.989", TwoAssetReleasesJson, ".exe");
        var behind = AppUpdateChecker.Evaluate("1.1.0.988", TwoAssetReleasesJson, ".exe");

        Assert.False(upToDate.IsUpdateAvailable);
        Assert.True(behind.IsUpdateAvailable);
        Assert.Equal("1.1.0.989", behind.LatestVersion);
    }

    [Theory]
    [InlineData("Kandoo-Setup-x64.exe")]
    [InlineData("kandoo-app-android-release.apk")]
    public void ExtractVersionFromNotes_prefers_the_named_assets_stamp(string assetName)
    {
        const string body = "- **Kandoo-Setup-x64.exe**: version=1.1.0.989\n- **kandoo-app-android-release.apk**: version=1.1.0.556";

        var version = AppUpdateChecker.ExtractVersionFromNotes(null, body, assetName);

        Assert.Equal(assetName.EndsWith(".apk") ? "1.1.0.556" : "1.1.0.989", version);
    }

    // ---- Q-REVIEW-PR98 note 1: a partial publish must not answer for the other platform ----

    private const string OnlyInstallerPublished = """
    [
      {
        "tag_name": "main-latest",
        "name": "Kandoo — latest main build",
        "draft": false,
        "body": "Kandoo — latest main build.\n\n- **Kandoo-Setup-x64.exe**: version=1.1.0.989",
        "assets": [
          {
            "name": "Kandoo-Setup-x64.exe",
            "browser_download_url": "https://github.com/majid-ghanbari-dost/Kandoo/releases/download/main-latest/Kandoo-Setup-x64.exe"
          },
          {
            "name": "kandoo-app-android-release.apk",
            "browser_download_url": "https://github.com/majid-ghanbari-dost/Kandoo/releases/download/main-latest/kandoo-app-android-release.apk"
          }
        ]
      }
    ]
    """;

    [Fact]
    public void A_partial_publish_does_not_lend_the_installers_version_to_the_apk()
    {
        // The APK bullet has not been written yet, so the only stamp in the body belongs to the
        // installer. Returning it would report 1.1.0.989 to an Android user: the same phantom
        // update the per-asset fix removed, reached through a narrower door.
        var version = AppUpdateChecker.ExtractVersionFromNotes(
            "Kandoo — latest main build",
            "- **Kandoo-Setup-x64.exe**: version=1.1.0.989",
            "kandoo-app-android-release.apk");

        Assert.Null(version);
    }

    [Fact]
    public void A_partial_publish_still_answers_for_the_asset_that_was_published()
    {
        var version = AppUpdateChecker.ExtractVersionFromNotes(
            "Kandoo — latest main build",
            "- **Kandoo-Setup-x64.exe**: version=1.1.0.989",
            "Kandoo-Setup-x64.exe");

        Assert.Equal("1.1.0.989", version);
    }

    [Fact]
    public void A_partial_publish_reports_cannot_compare_instead_of_a_wrong_update()
    {
        var info = AppUpdateChecker.Evaluate("1.1.0.556", OnlyInstallerPublished, ".apk");

        Assert.False(info.IsUpdateAvailable);
        // The honest answer, not a fabricated "a newer version exists".
        Assert.DoesNotContain("موجود است", info.StatusMessage);
    }

    [Fact]
    public void An_unattributed_stamp_is_still_trusted()
    {
        // Older releases and single-asset releases write a bare 'version=...' with no asset name.
        // Those must keep working: the note is about wrongly-attributed stamps, not all stamps.
        Assert.Equal("1.1.0.7",
            AppUpdateChecker.ExtractVersionFromNotes(null, "version=1.1.0.7", "kandoo-app-android-release.apk"));
    }

    [Fact]
    public void ExtractVersionFromNotes_without_an_asset_name_still_reads_a_single_stamp()
    {
        // The no-asset-name path must keep working for a release published with one asset.
        Assert.Equal("1.1.0.7", AppUpdateChecker.ExtractVersionFromNotes(null, "version=1.1.0.7"));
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
