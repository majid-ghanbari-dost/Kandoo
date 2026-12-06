using System.Text;
using Kandoo.App.Logic;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// M-027 §1 (C-HOLOO with C-PLAT): the screenshot job could only capture the launch frame because the
/// app had no way to be told which screen to open; every identical frame was discarded and reported as
/// "no navigation hook". This pins the contract the harness now relies on.
/// </summary>
public sealed class ScreenAuditPlanTests
{
    [Fact]
    public void EveryPlannedScreen_ResolvesToAPageType()
    {
        Assert.NotEmpty(ScreenAuditPlan.ScreenNames);
        foreach (var screen in ScreenAuditPlan.ScreenNames)
        {
            var pageType = ScreenAuditPlan.PageTypeFor(screen);
            Assert.False(string.IsNullOrWhiteSpace(pageType), $"{screen} has no page type");
            Assert.EndsWith("Page", pageType, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ScreenNamesAreUniqueAndCaseInsensitive()
    {
        Assert.Equal(ScreenAuditPlan.ScreenNames.Count, ScreenAuditPlan.ScreenNames.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal("Products", ScreenAuditPlan.ResolveScreenName("products"));
        Assert.Equal("Products", ScreenAuditPlan.ResolveScreenName("  PRODUCTS  "));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ProductForm")]
    [InlineData("../Settings")]
    public void AnUnknownScreenName_IsRefusedInsteadOfCapturingTheWrongPage(string? requested)
    {
        // The old failure: one PNG per expected name, all of them the same frame. Refusing is the
        // honest behaviour, and the caller falls back to the normal start screen.
        Assert.Null(ScreenAuditPlan.ResolveScreenName(requested));
        Assert.Null(ScreenAuditPlan.PageTypeFor(requested));
    }

    [Fact]
    public void TheAuditPackCoversTheScreensTheOwnerReportedDefectsOn()
    {
        // M-027 §1 names these explicitly: the product form (group controls, dark labels) and the
        // invoice screen. They must be openable, or the job cannot produce the evidence.
        Assert.Contains("Product", ScreenAuditPlan.ScreenNames);
        Assert.Contains("Invoice", ScreenAuditPlan.ScreenNames);
        Assert.Contains("Settings", ScreenAuditPlan.ScreenNames);
        Assert.Contains("Products", ScreenAuditPlan.ScreenNames);
        Assert.Contains("Customers", ScreenAuditPlan.ScreenNames);
        Assert.Contains("Invoices", ScreenAuditPlan.ScreenNames);
        Assert.Contains("Review", ScreenAuditPlan.ScreenNames);
        Assert.Contains("Devices", ScreenAuditPlan.ScreenNames);
        Assert.Contains("States", ScreenAuditPlan.ScreenNames);
    }

    [Fact]
    public void DataBackedScreens_AreTheOnesTheAuditMustPopulate()
    {
        foreach (var screen in new[] { "Products", "Customers", "Invoices", "Review", "Devices" })
        {
            Assert.Contains(screen, ScreenAuditPlan.RequiresData);
        }

        // Setup / States are the empty and error states; they must not be forced to load data.
        Assert.DoesNotContain("States", ScreenAuditPlan.RequiresData);
    }

    [Fact]
    public void EvidenceFileName_MatchesTheDocsEvidenceConvention()
    {
        Assert.Equal("Product-dark.png", ScreenAuditPlan.EvidenceFileName("product", "DARK"));
        Assert.Equal("Settings-light.png", ScreenAuditPlan.EvidenceFileName("Settings", "light"));
        // The end-of-page frame must not overwrite the top frame.
        Assert.Equal("Products-end-dark.png", ScreenAuditPlan.EndStateEvidenceFileName("products", "DARK"));
        Assert.NotEqual(
            ScreenAuditPlan.EvidenceFileName("Products", "dark"),
            ScreenAuditPlan.EndStateEvidenceFileName("Products", "dark"));
    }

    [Fact]
    public void CaptureIsRequested_OnlyWhenTheVariableIsSet()
    {
        Assert.False(ScreenAuditPlan.IsCaptureRequested(null));
        Assert.False(ScreenAuditPlan.IsCaptureRequested(""));
        Assert.True(ScreenAuditPlan.IsCaptureRequested("Products"));
    }

    [Fact]
    public void TheLauncherConstructsAPageForEveryPlannedScreen()
    {
        // ScreenAuditLauncher is compiled only into the app (it constructs MAUI pages), so its switch is
        // pinned here: a screen in the plan without a branch would fall back to the role home and the
        // capture would be mislabelled.
        var launcher = File.ReadAllText(
            P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/ScreenAuditLauncher.cs"), Encoding.UTF8);

        foreach (var screen in ScreenAuditPlan.ScreenNames)
        {
            var pageType = ScreenAuditPlan.PageTypeFor(screen);
            Assert.NotNull(pageType);
            Assert.Contains($"\"{screen}\" =>", launcher, StringComparison.Ordinal);
            // The review queue is built by the same factory the sidebar uses (so the audit photographs
            // the page an owner sees, not a second construction of it).
            var construction = pageType == "ReviewQueuePage"
                ? "StoreSidebarHelper.CreateReviewPage("
                : $"new {pageType}(";
            Assert.Contains(construction, launcher, StringComparison.Ordinal);
        }

        // An unknown name returns null so the caller can fall back to the role home.
        Assert.Contains("_ => null", launcher, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCaptureScriptCapturesExactlyTheScreensTheAppCanOpen()
    {
        // The script and the app must agree, or a run silently stops producing evidence for a screen
        // (or asks for a name the app refuses and photographs the start screen under the wrong name).
        var script = File.ReadAllText(
            P31VectorReplayTests.FindRepositoryFile("scripts/Capture-AppScreens.ps1"), Encoding.UTF8);
        var match = System.Text.RegularExpressions.Regex.Match(script, @"\$navScreens\s*=\s*@\((?<list>[^)]*)\)");
        Assert.True(match.Success, "the capture script no longer declares $navScreens");

        var scripted = System.Text.RegularExpressions.Regex
            .Matches(match.Groups["list"].Value, "'([A-Za-z]+)'")
            .Select(m => m.Groups[1].Value)
            .ToArray();

        Assert.Equal(ScreenAuditPlan.ScreenNames.OrderBy(n => n, StringComparer.Ordinal),
            scripted.OrderBy(n => n, StringComparer.Ordinal));
    }

    [Fact]
    public void EveryScreenAlsoHasAnEndOfPageFrame()
    {
        // M-027 §1: "every page scrolled to its end (not only the top)". The first evidence run proved
        // what a missing end frame looks like: the product form's group row sat 172px below the frame
        // and the checks reported it as "clipped". The end frame comes from the same launch with
        // KANDOO_SCROLL=end, so the plan must expose that switch and the script must use it.
        var script = File.ReadAllText(
            P31VectorReplayTests.FindRepositoryFile("scripts/Capture-AppScreens.ps1"), Encoding.UTF8);

        Assert.True(ScreenAuditPlan.IsEndScrollRequested("end"));
        Assert.False(ScreenAuditPlan.IsEndScrollRequested("top"));
        Assert.False(ScreenAuditPlan.IsEndScrollRequested(null));

        Assert.Contains("$env:KANDOO_SCROLL", script, StringComparison.Ordinal);
        Assert.Contains("Scroll = 'end'", script, StringComparison.Ordinal);
        Assert.Contains("\"$screen-end\"", script, StringComparison.Ordinal);

        // The app side must honour it, on the page it just opened.
        var appCs = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/App.xaml.cs"), Encoding.UTF8);
        Assert.Contains("ScreenAuditPlan.IsEndScrollRequested()", appCs, StringComparison.Ordinal);
        Assert.Contains("ScreenAuditLauncher.ScrollToEnd(startPage)", appCs, StringComparison.Ordinal);
    }

    [Fact]
    public void AHublessCaptureCannotSilentlyPass()
    {
        // M-027 §1 requires the list pages WITH DATA. The b8d7175 run had no Hub, wrote a note in the
        // INDEX, and still exited 0 - so the job was green while proving nothing about the data set.
        var script = File.ReadAllText(
            P31VectorReplayTests.FindRepositoryFile("scripts/Capture-AppScreens.ps1"), Encoding.UTF8);

        Assert.Contains("EVIDENCE_HUB_MISSING", script, StringComparison.Ordinal);
        Assert.Contains("if ($hubMissing) { exit 1 }", script, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCaptureRunsBeforeTheStagedHubIsDeleted()
    {
        // The b8d7175 run captured after "Remove staged Hub" and reported EVIDENCE_HUB_UNAVAILABLE:
        // every list screen was photographed empty. The order is part of the evidence contract.
        var workflow = File.ReadAllText(
            P31VectorReplayTests.FindRepositoryFile(".github/workflows/ci.yml"), Encoding.UTF8);

        var capture = workflow.IndexOf("Capture app screens light+dark and run visual checks", StringComparison.Ordinal);
        var removal = workflow.IndexOf("Remove staged Hub (the app publish artifact must not contain a Hub)", StringComparison.Ordinal);
        Assert.True(capture > 0 && removal > 0, "the capture or the Hub-removal step was renamed");
        Assert.True(capture < removal, "the M-027 capture runs after the staged Hub is deleted, so it has no data");
    }

    [Fact]
    public void TheVisualChecksCannotBeDowngradedToWarningsInCi()
    {
        var script = File.ReadAllText(
            P31VectorReplayTests.FindRepositoryFile("scripts/Capture-AppScreens.ps1"), Encoding.UTF8);
        var workflow = File.ReadAllText(
            P31VectorReplayTests.FindRepositoryFile(".github/workflows/ci.yml"), Encoding.UTF8);

        // M-027 §2: "fail the build". The escape hatch exists for local runs but is never passed by CI,
        // and the capture step has no continue-on-error.
        Assert.Contains("exit 1", script, StringComparison.Ordinal);
        Assert.DoesNotContain("ChecksReportOnly $true", workflow, StringComparison.Ordinal);
        Assert.DoesNotContain("ChecksReportOnly -", workflow, StringComparison.Ordinal);

        var step = workflow.Substring(workflow.IndexOf(
            "Capture app screens light+dark and run visual checks", StringComparison.Ordinal));
        var stepEnd = step.IndexOf("- name:", StringComparison.Ordinal);
        var body = stepEnd > 0 ? step[..stepEnd] : step[..Math.Min(step.Length, 800)];
        Assert.DoesNotContain("continue-on-error", body, StringComparison.Ordinal);
    }

    [Fact]
    public void ARepeated401_DoesNotRedownloadTheFrame_InTheNormalTrackingMode()
    {
        // The duplicate guard compares against the PREVIOUS screen of the same theme. A list screen whose
        // own frame repeats (two runs, same data) is still a legitimate capture, so the guard is scoped by
        // theme and reset per theme - this pins that the reset exists, because resetting it per SCREEN
        // was the old behaviour that discarded real screens.
        var script = File.ReadAllText(
            P31VectorReplayTests.FindRepositoryFile("scripts/Capture-AppScreens.ps1"), Encoding.UTF8);

        Assert.Contains("$previousHashes = @{}", script, StringComparison.Ordinal);
        Assert.Contains("$previousHashes.ContainsKey($theme)", script, StringComparison.Ordinal);
    }

    [Fact]
    public void AppStartup_HonoursTheRequestedScreen_WithoutTouchingTheNormalPath()
    {
        var appCs = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/App.xaml.cs"), Encoding.UTF8);

        Assert.Contains("ScreenAuditPlan.IsCaptureRequested()", appCs, StringComparison.Ordinal);
        Assert.Contains("ScreenAuditLauncher.Create(", appCs, StringComparison.Ordinal);
        // The force-setup hook and the role-based start must both survive.
        Assert.Contains("KANDOO_FORCE_SETUP", appCs, StringComparison.Ordinal);
        Assert.Contains("RoleStartPages.HomeFor(profile, profiles)", appCs, StringComparison.Ordinal);
        // An unknown screen must fall back, never crash the launch.
        Assert.Contains("?? RoleStartPages.HomeFor(auditProfile, profiles)", appCs, StringComparison.Ordinal);
        // The harness start must work on a machine with no stored profile (a CI runner), and the
        // fallback profile is a store profile - the only role a Windows install has.
        Assert.Contains("var auditProfile = profile ?? new LocalUserProfile(AppUserRole.Store);", appCs, StringComparison.Ordinal);
    }
}

/// <summary>
/// M-027 §2: the three automatic visual checks that must fail the build.
/// </summary>
public sealed class VisualCheckRulesTests
{
    [Theory]
    [InlineData(1.18)] // the PO's dark-theme label measurement
    [InlineData(3.0)]
    [InlineData(4.49)]
    public void ContrastBelowAa_Fails(double ratio) => Assert.True(VisualCheckRules.FailsContrast(ratio));

    [Theory]
    [InlineData(4.5)]
    [InlineData(7.1)]
    [InlineData(21.0)]
    public void ContrastAtOrAboveAa_Passes(double ratio) => Assert.False(VisualCheckRules.FailsContrast(ratio));

    [Fact]
    public void TextBeyondTheCapturedEdge_CountsAsClipped()
    {
        // Full-height capture is the rule; an element that is PARTLY past the frame is the defect.
        Assert.True(VisualCheckRules.FailsClipping(elementWidth: 200, elementTop: 790, elementHeight: 40, imageHeight: 800));
        Assert.False(VisualCheckRules.FailsClipping(elementWidth: 200, elementTop: 700, elementHeight: 40, imageHeight: 800));
    }

    [Fact]
    public void A_RowBelowTheFrame_IsNotClipped()
    {
        // The first evidence run (b8d7175) failed Product-*.png for rows that were simply further down the
        // ScrollView ("بدون گروه runs 172px past the captured bottom"). A page taller than the window is
        // normal; only a run the edge cuts through is a defect.
        Assert.False(VisualCheckRules.FailsClipping(elementWidth: 200, elementTop: 972, elementHeight: 40, imageHeight: 720));
        Assert.True(VisualCheckRules.FailsClipping(elementWidth: 200, elementTop: 700, elementHeight: 40, imageHeight: 720));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.05)]
    [InlineData(0.25)]
    public void AccentsAndTheNavigationRail_AreNotAWrongTheme(double share) =>
        Assert.False(VisualCheckRules.FailsInvertedFrameShare(share));

    [Fact]
    public void AWholeFrameInTheOppositeTheme_IsAWrongTheme() =>
        Assert.True(VisualCheckRules.FailsInvertedFrameShare(0.6));

    [Theory]
    [InlineData("http://localhost:62720")]                 // the owner's DEF-10 port on screen
    [InlineData("No connection could be made ... (localhost:49545)")] // the M-025 symptom
    [InlineData("System.InvalidOperationException")]
    [InlineData("Hub product request failed with HTTP 401.")]
    [InlineData("Bearer abcdef123456")]
    [InlineData("   at Kandoo.App.ProductsPage.Load()")]
    public void TechnicalText_OnAStoreScreen_IsALeak(string text)
    {
        Assert.True(VisualCheckRules.IsTechnicalLeak(text));
        Assert.NotNull(VisualCheckRules.ExplainLeak(text));
    }

    [Theory]
    [InlineData("سرویس کندو در دسترس نیست")]
    [InlineData("هیچ کالایی یافت نشد")]
    [InlineData("فاکتور دیجیتال کندو صادر شد. شمارهٔ فاکتور: ۱۲")]
    [InlineData("۱۲۳۴۵۶")] // a Persian number is data, not a port
    public void StoreFacingText_IsNotALeak(string text)
    {
        Assert.False(VisualCheckRules.IsTechnicalLeak(text));
        Assert.Null(VisualCheckRules.ExplainLeak(text));
    }

    [Fact]
    public void EmptyText_IsNeverALeak() => Assert.False(VisualCheckRules.IsTechnicalLeak(null));

    [Fact]
    public void TheMeasuredRatios_MatchKnownReferencePairs()
    {
        // Black on white is the 21:1 maximum, and identical colours are 1:1: if either of these is wrong
        // the whole report is wrong, so the arithmetic is pinned rather than trusted.
        Assert.Equal(21.0, VisualCheckRules.ContrastRatio(0, 0, 0, 255, 255, 255), 2);
        Assert.Equal(1.0, VisualCheckRules.ContrastRatio(120, 120, 120, 120, 120, 120), 2);
        Assert.Equal(VisualCheckRules.ContrastRatio(0, 0, 0, 255, 255, 255),
            VisualCheckRules.ContrastRatio(255, 255, 255, 0, 0, 0), 6);
    }

    [Theory]
    [InlineData(0xFF, 0xFF, 0xFF)] // white card on a dark page
    [InlineData(0xF2, 0xF2, 0xF2)]
    public void NearWhiteBoxOnADarkPage_IsDetected(int red, int green, int blue) =>
        Assert.True(VisualCheckRules.IsInvertedBox(red, green, blue, darkPage: true));

    [Fact]
    public void ADarkCardOnADarkPage_IsNotAnInvertedBox() =>
        Assert.False(VisualCheckRules.IsInvertedBox(0x1E, 0x1E, 0x1E, darkPage: true));

    [Fact]
    public void ANearBlackBoxOnALightPage_IsDetected() =>
        Assert.True(VisualCheckRules.IsInvertedBox(0x00, 0x00, 0x00, darkPage: false));

    [Fact]
    public void ARegionWithoutItsOwnText_IsNotASample()
    {
        // The b8d7175 report failed Settings-dark at "1:1 'مسیر پوشه گزارش‌های خطا روی دستگاه'": the
        // element was a flat container, so darkest == lightest and the check saw an unreadable label that
        // was never on screen. A region must contain a pixel clearly away from its own background.
        Assert.False(VisualCheckRules.HasMeasurableText(0.0));
        Assert.False(VisualCheckRules.HasMeasurableText(0.04));
        Assert.True(VisualCheckRules.HasMeasurableText(0.05));
        Assert.True(VisualCheckRules.HasMeasurableText(0.6));
        Assert.False(VisualCheckRules.HasMeasurableText(double.NaN));
    }

    [Fact]
    public void TheSameRuleKeepsTheRealDefectsMeasurable()
    {
        // The two defects that WERE real in b8d7175 have to stay measurable, or fixing the false
        // positives would silently hide them:
        //   * dark row label Ink #2B1D0E on the dark card #2A221C -> 1.04:1, distance ~0.0 -> caught by
        //     the box/label test above, not by the "is there text" gate;
        //   * the custom-field placeholder #5A4630 on white -> 8.9:1? no: white box ON A DARK PAGE, which
        //     is the inverted-box rule.
        // A glyph on its own background must always clear the gate, whatever the ratio.
        var inkOnDarkCard = VisualCheckRules.ContrastRatio(0x2B, 0x1D, 0x0E, 0x2A, 0x22, 0x1C);
        Assert.True(inkOnDarkCard < 1.1);

        var placeholderOnWhite = VisualCheckRules.ContrastRatio(0x5A, 0x46, 0x30, 0xFF, 0xFF, 0xFF);
        Assert.True(placeholderOnWhite >= 4.5);
        Assert.True(VisualCheckRules.IsInvertedBox(0xFF, 0xFF, 0xFF, darkPage: true));

        // Ink on the cream accent (the buttons the first version wrongly failed at 1.38:1).
        var inkOnWax = VisualCheckRules.ContrastRatio(0x2B, 0x1D, 0x0E, 0xF5, 0xE9, 0xC8);
        Assert.True(inkOnWax >= 4.5);
    }

    [Fact]
    public void AnUnmeasurablePair_FailsClosed()
    {
        // If sampling could not produce a number, the build must fail rather than pass silently.
        Assert.True(VisualCheckRules.FailsContrast(double.NaN));
    }
}
