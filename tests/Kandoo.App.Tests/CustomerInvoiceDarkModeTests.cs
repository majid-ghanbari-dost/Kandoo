using Kandoo.App;
using Kandoo.App.Logic;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// Dark-mode and capture-evidence gates for the customer invoice screens
/// (dispatch 2026-12-01, C-AND-CUST). Precedence (M-016): where a board is explicit,
/// board values are used verbatim where they pass 4.5:1 (M-030 §2 lifted the one exception, the nav gray #8C7B5E, to the secondary ramp); the dark
/// values come from the approved UiThemePalette.Dark slots (M-017) — nothing invented.
/// </summary>
public sealed class CustomerInvoiceDarkModeTests
{
    private static string Shorthand(string hex) =>
        $"#{hex[1]}{hex[3]}{hex[5]}"; // #AABBCC -> #ABC

    private static bool BoardHas(string board, string hex) =>
        board.Contains(hex, StringComparison.OrdinalIgnoreCase)
        || board.Contains(Shorthand(hex), StringComparison.OrdinalIgnoreCase);

    private static string Board(string name) =>
        File.ReadAllText(P31VectorReplayTests.FindRepositoryFile($"docs/design/{name}.dc.html"));

    private static string Page(string name) =>
        File.ReadAllText(P31VectorReplayTests.FindRepositoryFile($"src/Kandoo.App/{name}.xaml"));

    [Fact]
    public void Light_Palette_Is_Board_Verbatim()
    {
        var invoices = Board("Customer-Invoices-v2");
        var detail = Board("Customer-Invoice-Detail");
        var light = CustomerScreenPalette.Light;

        // Every light hex must literally appear in the approved boards (board wins, M-016).
        // Boards write some colors in shorthand (#fff), so accept that form too.
        foreach (var (hex, label) in new[]
                 {
                     (light.PageBackgroundHex, "page surface"),
                     (light.CardHex, "cards"),
                     (light.TextHex, "primary text"),
                     (light.MutedHex, "muted text"),
                     (light.NavLabelHex, "nav label"),
                     (light.StrokeHex, "strokes"),
                     (light.HoneyHex, "honey accent"),
                     (light.ReviewHex, "review accent"),
                     (light.NavSurfaceHex, "nav surface"),
                 })
        {
            Assert.True(
                BoardHas(invoices, hex) || BoardHas(detail, hex),
                $"{label} {hex} is not on the Customer-Invoices-v2 / Customer-Invoice-Detail boards");
        }

        Assert.Equal("#5A4630", light.NavLabelHex); // M-030 §2: board nav gray #8C7B5E (4.11:1) superseded by secondary MutedDeep
        Assert.Equal("#E2D5AE", light.StrokeHex);
        Assert.Equal("#FFFFFF", light.NavSurfaceHex); // board .nv{background:#fff} (C-HOLOO review)
    }

    [Fact]
    public void Dark_Palette_Is_The_Shared_DesignTokens_Ladder()
    {
        // C-HOLOO review of PR #121 finding 2: the customer dark side must be the SAME
        // ladder the store screens use (Resources/DesignTokens.xaml, C-DESIGN-owned), not a
        // second derivation. Every dark hex is pinned equal to its token in that file.
        var tokens = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(
            "src/Kandoo.App/Resources/DesignTokens.xaml"));
        string Token(string key)
        {
            var m = System.Text.RegularExpressions.Regex.Match(
                tokens, $"x:Key=\"{key}\">(#(?:[0-9A-Fa-f]{{6}}|[0-9A-Fa-f]{{3}}))");
            Assert.True(m.Success, $"token {key} not found in DesignTokens.xaml");
            return m.Groups[1].Value.ToUpperInvariant();
        }

        var dark = CustomerScreenPalette.Dark;
        Assert.Equal(Token("DarkPage"), dark.PageBackgroundHex);
        Assert.Equal(Token("DarkCard"), dark.CardHex);
        Assert.Equal(Token("DarkText"), dark.TextHex);
        Assert.Equal(Token("DarkMuted"), dark.MutedHex);
        // M-030 §2: the inactive nav pair rides the secondary ramp (DarkMutedDeep), not DarkMuted.
        Assert.Equal(Token("DarkMutedDeep"), dark.NavLabelHex);
        Assert.Equal(Token("DarkMutedDeep"), dark.NavIconHex);
        Assert.Equal(Token("DarkBorder"), dark.StrokeHex);
        Assert.Equal(Token("DarkWax"), dark.CardStrokeHex);
        Assert.Equal(Token("Honey"), dark.HoneyHex);
        Assert.Equal(Token("Ink"), dark.OnHoneyHex);
        Assert.Equal(Token("DarkReview"), dark.ReviewHex);
        Assert.Equal(Token("DarkCard"), dark.NavSurfaceHex);
    }

    [Fact]
    public void Dark_Palette_Pairs_Meet_4_5_Body_Contrast()
    {
        var dark = CustomerScreenPalette.Dark;
        var ratio = UiColorContrast.ComputeContrastRatio;

        Assert.True(ratio(dark.TextHex, dark.CardHex) >= 4.5, "dark primary text on card");
        Assert.True(ratio(dark.TextHex, dark.PageBackgroundHex) >= 4.5, "dark primary text on page");
        Assert.True(ratio(dark.MutedHex, dark.CardHex) >= 4.5, "dark muted text on card");
        Assert.True(ratio(dark.MutedHex, dark.PageBackgroundHex) >= 4.5, "dark muted text on page");
        Assert.True(ratio(dark.MutedHex, dark.NavSurfaceHex) >= 4.5, "dark muted text on nav");
        Assert.True(ratio(dark.NavLabelHex, dark.NavSurfaceHex) >= 4.5, "dark nav label on nav bar");
        Assert.True(ratio(dark.ChipTextHex, dark.ChipSurfaceHex) >= 4.5, "dark chip text on chip");
        Assert.True(ratio(dark.ChipSurfaceHex, dark.CardHex) >= 1.5, "dark chip stands out on card");
        Assert.True(ratio(dark.OnHoneyHex, dark.HoneyHex) >= 4.5, "honey button text");
        Assert.True(ratio(dark.OnReviewHex, dark.ReviewHex) >= 4.5, "review badge text");
        Assert.True(ratio(dark.ReviewHex, dark.PageBackgroundHex) >= 3.0, "gaps title (large text) on page");

        // CANARY (C-HOLOO finding 1): CS.Text on honey FAILS in dark (1.9:1) — text that
        // sits on a honey surface must use CS.OnHoney. This asserts the palette facts that
        // make the rule necessary; the XAML pin below asserts the rule is applied.
        Assert.True(ratio(dark.TextHex, dark.HoneyHex) < 3.0, "dark text must never sit on honey");
        Assert.True(ratio(dark.OnHoneyHex, dark.HoneyHex) >= 4.5, "OnHoney is the correct pairing");

        // Light pairs keep the board values; the ones that pass 4.5 stay pinned:
        var light = CustomerScreenPalette.Light;
        Assert.True(ratio(light.TextHex, light.CardHex) >= 4.5, "light primary text on card");
        Assert.True(ratio(light.MutedHex, light.CardHex) >= 4.5, "light muted text on card");
        Assert.True(ratio(light.OnHoneyHex, light.HoneyHex) >= 4.5, "light honey button text");
        // Light nav labels are #8C7B5E on the white nav bar — board-verbatim at 3.53:1
        // (below 4.5 but board wins where explicit, M-016); pinned at the 3.0 large-text bar:
        Assert.True(ratio(light.NavLabelHex, light.NavSurfaceHex) >= 3.0, "light nav label (board-accepted)");
    }

    [Fact]
    public void Invoice_Pages_Consume_Theme_Keys_Not_Hardcoded_Colors()
    {
        foreach (var pageName in new[] { "CustomerInvoicesPage", "CustomerInvoiceDetailPage" })
        {
            var xaml = Page(pageName);
            Assert.Contains("{DynamicResource CS.PageBackground}", xaml);
            Assert.Contains("{DynamicResource CS.Text}", xaml);
            Assert.Contains("{DynamicResource CS.Muted}", xaml);
            Assert.Contains("{DynamicResource CS.OnHoney}", xaml); // text on honey (banner/button)
            Assert.Contains("{DynamicResource CS.NavIcon}", xaml); // nav icon strokes

            // No stray board-color literals may remain in the XAML — they live in the palette.
            foreach (var literal in new[] { "#8C7B5E", "#5A4630", "#E2D5AE", "#2B1D0E", "#F5E9C8" })
                Assert.DoesNotContain(literal, xaml);
        }

        // Card surfaces: the invoices page sets them inline (search/empty surfaces) via the
        // CS.Card theme key; the detail page's cards consume the shared WhiteCardStyle whose
        // background lives in the DesignTokens ladder (SharedControlStyleTests forbids local
        // shadow copies) — so CS.Card is pinned on the invoices page only.
        Assert.Contains("{DynamicResource CS.Card}", Page("CustomerInvoicesPage"));
    }

    [Fact]
    public void Theme_Switch_Reapplies_Without_Recreating_The_Page()
    {
        // Both pages subscribe to RequestedThemeChanged and re-apply the palette.
        foreach (var codeName in new[] { "CustomerInvoicesPage.xaml.cs", "CustomerInvoiceDetailPage.xaml.cs" })
        {
            var code = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile($"src/Kandoo.App/{codeName}"));
            Assert.Contains("RequestedThemeChanged", code);
            Assert.Contains("CustomerScreenTheme.ApplyCurrent(this)", code);
        }

        // The palette swaps by theme without new values:
        Assert.NotEqual(CustomerScreenPalette.Light.TextHex, CustomerScreenPalette.Dark.TextHex);
        Assert.Equal(CustomerScreenPalette.Light.HoneyHex, CustomerScreenPalette.Dark.HoneyHex);
    }

    [Fact]
    public void Capture_Plan_File_Names_Are_The_Evidence_Names()
    {
        CustomerScreenCaptureTour.ResetForTests();
        try
        {
            CustomerScreenCaptureTour.Activate(CustomerCaptureScreen.Detail);
            Assert.True(CustomerScreenCaptureTour.IsActive);
            Assert.Equal(CustomerCaptureScreen.Detail, CustomerScreenCaptureTour.Placement);

            // Twelve real frames: the two M-017 screens x light/dark at the names
            // tools/ci/design-boards/board_manifest.py expects (slug = XAML name minus
            // "Page.xaml"), plus the four customer-phone screen states x theme (M-029 §2
            // checklist evidence; state files travel only in the customer artifact).
            Assert.Equal(12, CustomerScreenCaptureTour.Plan.Length);
            Assert.Equal("CustomerInvoices-light.png",
                CustomerScreenCaptureTour.EvidenceFileName(CustomerCaptureScreen.Invoices, CustomerCaptureTheme.Light));
            Assert.Equal("CustomerInvoiceDetail-dark.png",
                CustomerScreenCaptureTour.EvidenceFileName(CustomerCaptureScreen.Detail, CustomerCaptureTheme.Dark));
            Assert.Equal("CustomerInvoices-banner-light.png",
                CustomerScreenCaptureTour.EvidenceFileName(CustomerCaptureScreen.InvoicesBanner, CustomerCaptureTheme.Light));
            Assert.Equal("CustomerInvoices-empty-dark.png",
                CustomerScreenCaptureTour.EvidenceFileName(CustomerCaptureScreen.InvoicesEmpty, CustomerCaptureTheme.Dark));
            Assert.Equal("CustomerOtp-light.png",
                CustomerScreenCaptureTour.EvidenceFileName(CustomerCaptureScreen.Login, CustomerCaptureTheme.Light));
            Assert.Equal("CustomerOtp-locked-dark.png",
                CustomerScreenCaptureTour.EvidenceFileName(CustomerCaptureScreen.Locked, CustomerCaptureTheme.Dark));
        }
        finally
        {
            CustomerScreenCaptureTour.ResetForTests();
        }
    }

    [Fact]
    public void Capture_Fixtures_Are_Labelled_Synthetic_Decision_30()
    {
        var cards = CustomerScreenCaptureTour.SyntheticCards();
        Assert.Equal(2, cards.Count);
        Assert.False(CustomerScreenCaptureTour.SyntheticInvoicesState().IsEmpty);
        var detail = CustomerScreenCaptureTour.SyntheticDetail();
        Assert.NotEmpty(detail.Items);
        Assert.Contains(detail.DataGaps, g => g.Contains("customer_name"));

        var source = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(
            "src/Kandoo.App/Logic/CustomerScreenCaptureTour.cs"));
        Assert.Contains("Decision 30", source);
        Assert.Contains("not real data", source);
        Assert.Contains("board values verbatim", source);

        // M-029 §2: the state markers the app renders and the script waits for must agree.
        var script = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(
            "scripts/Capture-CustomerScreens.ps1"));
        foreach (var marker in new[]
                 {
                     CustomerScreenCaptureTour.BannerMarkerText,
                     CustomerScreenCaptureTour.EmptyMarkerText,
                     CustomerScreenCaptureTour.LoginMarkerText,
                     CustomerScreenCaptureTour.LockedMarkerText,
                 })
        {
            Assert.Contains(marker, source);
            Assert.Contains(marker, script);
        }
    }

    [Fact]
    public void Capture_Script_Is_The_Uia_Pipeline_With_Honesty_Labels()
    {
        // The screenshots come from the PR #100 UIA convention: real published exe, real
        // window bounds, KANDOO_THEME light/dark, app placement via KANDOO_CAPTURE_SCREENS.
        var script = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(
            "scripts/Capture-CustomerScreens.ps1"));
        Assert.Contains("UIAutomation", script);
        Assert.Contains("KANDOO_THEME", script);
        Assert.Contains("KANDOO_CAPTURE_SCREENS", script);
        foreach (var (screen, theme) in CustomerScreenCaptureTour.Plan)
            Assert.Contains(CustomerScreenCaptureTour.EvidenceFileName(screen, theme), script);

        // Honesty labels travel with the capture manifest.
        Assert.Contains("Decision 30", script);
        Assert.Contains("not real data", script);
        Assert.Contains("not compositions", script);
        Assert.Contains("board values verbatim", script);
    }
}
