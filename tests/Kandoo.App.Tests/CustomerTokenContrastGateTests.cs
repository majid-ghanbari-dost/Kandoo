using Kandoo.App;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// M-026 §2 / M-030 §1–§2 parity (dispatch round 4, R-028 row 6): every TEXT token reaches
/// WCAG 4.5:1 against the surface it is used on, in BOTH themes, enforced failing-build.
/// The pairs are the ones the customer screens actually render — the CS.* palette
/// (<see cref="CustomerScreenPalette"/>), the CustomerOtpPage literal/ladder styles, and the
/// shared nav-tab labels — with drift pins against the XAML/ladder sources so a value change
/// forces this gate to be re-reviewed instead of silently re-passing.
/// </summary>
public sealed class CustomerTokenContrastGateTests
{
    private static void Assert45(string fgHex, string bgHex, string label)
    {
        var ratio = UiColorContrast.ComputeContrastRatio(fgHex, bgHex);
        Assert.True(ratio >= 4.5, $"{label}: {fgHex} on {bgHex} = {ratio:F2}:1 (needs 4.5:1)");
    }

    [Fact]
    public void Customer_Palette_Text_Pairs_Meet_4_5_In_Both_Themes()
    {
        foreach (var (theme, p) in new[] { ("light", CustomerScreenPalette.Light), ("dark", CustomerScreenPalette.Dark) })
        {
            Assert45(p.TextHex, p.PageBackgroundHex, $"{theme} primary text on page");
            Assert45(p.TextHex, p.CardHex, $"{theme} primary text on card");
            Assert45(p.TextHex, p.NavSurfaceHex, $"{theme} active nav label on nav surface");
            Assert45(p.MutedHex, p.PageBackgroundHex, $"{theme} muted text on page");
            Assert45(p.MutedHex, p.CardHex, $"{theme} muted text on card");
            Assert45(p.NavLabelHex, p.NavSurfaceHex, $"{theme} inactive nav label on nav surface");
            Assert45(p.OnHoneyHex, p.HoneyHex, $"{theme} banner/button label on honey");
            Assert45(p.OnReviewHex, p.ReviewHex, $"{theme} label on review surface");
            Assert45(p.ChipTextHex, p.ChipSurfaceHex, $"{theme} chip label on chip surface");
            Assert45(p.ReviewHex, p.CardHex, $"{theme} review text on card");
            Assert45(p.ReviewHex, p.PageBackgroundHex, $"{theme} review text on page");
        }
    }

    [Fact]
    public void Customer_Otp_Page_Text_Pairs_Meet_4_5_In_Both_Themes()
    {
        var xaml = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/CustomerOtpPage.xaml"));
        var tokens = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/Resources/DesignTokens.xaml"));

        // Drift pins: the page's consumed values and the ladder keys behind them must still be
        // these exact strings (they are the pairs asserted below — no drift without re-review).
        // Four sites share the secondary label pair (board labels, footer notes, and the
        // copy-error-report action label).
        Assert.Equal(4, Count(xaml, "Light=#5A4630, Dark={StaticResource DarkMuted}"));
        Assert.Equal(2, Count(xaml, "Light=#FFFFFF, Dark={StaticResource DarkCard}"));
        Assert.Contains("Light={StaticResource Wax}, Dark={StaticResource DarkWax}", xaml);
        Assert.Contains("Light={StaticResource Review}, Dark={StaticResource DarkReview}", xaml);
        Assert.Contains("Light={StaticResource Ink}, Dark={StaticResource DarkText}", xaml);
        Assert.Contains("x:Key=\"DarkMuted\">#B9AC93<", tokens);
        Assert.Contains("x:Key=\"DarkCard\">#2A221C<", tokens);
        Assert.Contains("x:Key=\"DarkWax\">#3D3225<", tokens);
        Assert.Contains("x:Key=\"DarkInput\">#322820<", tokens);
        Assert.Contains("x:Key=\"DarkText\">#F4EBDD<", tokens);
        Assert.Contains("x:Key=\"DarkReview\">#F19B6C<", tokens);

        // Light theme pairs (BoardLabel/Footer labels, titles, locked copy, buttons, inputs).
        Assert45("#5A4630", "#F5E9C8", "otp light labels on page (Wax)");
        Assert45("#5A4630", "#FFFFFF", "otp light labels on card");
        Assert45("#2B1D0E", "#F5E9C8", "otp light title/locked body on page");
        Assert45("#2B1D0E", "#FFFFFF", "otp light title/locked body on card");
        Assert45("#9A3B0A", "#FFFFFF", "otp light locked title on card");
        Assert45("#9A3B0A", "#F5E9C8", "otp light review text on page");
        Assert45("#2B1D0E", "#F2A900", "otp light honey button label");
        Assert45("#FFF8E7", "#2B1D0E", "otp light ink button label");
        Assert45("#2B1D0E", "#FFFFFF", "otp light input text/placeholder");

        // Dark theme pairs (the ladder tokens as consumed on DarkWax/DarkCard/DarkInput).
        Assert45("#B9AC93", "#3D3225", "otp dark labels on page (DarkWax)");
        Assert45("#B9AC93", "#2A221C", "otp dark labels on card (DarkCard)");
        Assert45("#B9AC93", "#322820", "otp dark input placeholder (DarkInput)");
        Assert45("#F4EBDD", "#3D3225", "otp dark title/locked body on page");
        Assert45("#F4EBDD", "#2A221C", "otp dark title/locked body on card");
        Assert45("#F4EBDD", "#322820", "otp dark input text (DarkInput)");
        Assert45("#F19B6C", "#2A221C", "otp dark locked title on card");
        Assert45("#F19B6C", "#3D3225", "otp dark review text on page (DarkWax)");
        Assert45("#2B1D0E", "#F2A900", "otp dark honey button label (same token both themes)");
        Assert45("#FFF8E7", "#2B1D0E", "otp dark ink button label (same token both themes)");
    }

    [Fact]
    public void Customer_Nav_Tab_Labels_Meet_The_M030_Ruling_In_Both_Themes()
    {
        // M-030 §2: "every stepper or tab label in the app" — active = primary text colour,
        // other tabs = secondary text colour, both ≥ 4.5:1 (the ruling the customer nav
        // labels follow per M-032 §2 — the board gray yields to it).
        var tokens = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/Resources/DesignTokens.xaml"));
        Assert.Contains("x:Key=\"MutedDeep\">#5A4630<", tokens);   // NavLabelStyle light
        Assert.Contains("x:Key=\"DarkMutedDeep\">#CDBC9F<", tokens); // NavLabelStyle dark
        Assert45("#5A4630", "#FFFFFF", "nav light inactive label on white nav bar");
        Assert45("#CDBC9F", "#2A221C", "nav dark inactive label on DarkCard nav bar");
        Assert45("#2B1D0E", "#FFFFFF", "nav light active label on white nav bar");
        Assert45("#F4EBDD", "#2A221C", "nav dark active label on DarkCard nav bar");

        // The label must RENDER at those colours: no opacity dim on the label or its
        // container (the disabled tab dims its icon only — the icon rule is 3:1).
        foreach (var page in new[]
                 {
                     "src/Kandoo.App/CustomerInvoicesPage.xaml",
                     "src/Kandoo.App/CustomerInvoiceDetailPage.xaml",
                 })
        {
            var xaml = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(page));
            Assert.Equal(1, Count(xaml, "Opacity=\"0.6\"")); // exactly one dim: the disabled icon
            Assert.Contains("<VerticalStackLayout Grid.Column=\"1\" Spacing=\"2\" Padding=\"0,6,0,0\">", xaml);
            Assert.DoesNotContain("Padding=\"0,6,0,0\" Opacity", xaml);
        }
    }

    private static int Count(string haystack, string needle)
    {
        var count = 0;
        for (var at = haystack.IndexOf(needle, StringComparison.Ordinal); at >= 0; at = haystack.IndexOf(needle, at + needle.Length, StringComparison.Ordinal))
            count++;
        return count;
    }
}
