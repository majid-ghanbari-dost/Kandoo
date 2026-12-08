using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// Quality-gate tests for the customer screens (Customer-Login-v2 and the customer
/// invoice screens): the brand logo wiring (M-015 §3/§4) and the color pairs.
/// M-016 precedence: where a board specifies a color, the BOARD value is asserted
/// verbatim even if it sits below the spec's 4.5:1 text bar; the >= 4.5 assertions
/// cover the board colors that pass (all of them except the nav-label gray).
/// </summary>
public sealed class CustomerLoginLogoAndContrastTests
{
    [Fact]
    public void Customer_Screens_Use_The_Owner_Brand_Logo_Not_A_Redrawn_Hex()
    {
        var page = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/CustomerOtpPage.xaml"));
        var csproj = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/Kandoo.App.csproj"));

        // Every customer screen references the compiled brand image …
        foreach (var screen in new[]
                 {
                     "src/Kandoo.App/CustomerOtpPage.xaml",
                     "src/Kandoo.App/CustomerInvoicesPage.xaml",
                     "src/Kandoo.App/CustomerInvoiceDetailPage.xaml",
                 })
        {
            var xaml = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(screen));
            Assert.Contains("kandoo_logo.png", xaml);
            // … and no hand-drawn hex mark (a redraw, forbidden by M-015 §4) remains.
            Assert.DoesNotContain("<Polygon", xaml);
            Assert.DoesNotContain("M17,27 L23,33 L35,19", xaml);
        }

        // The image is registered from the single source of truth, not a copied asset.
        Assert.Contains("assets/brand/kandoo-logo-128.png", csproj.Replace("\\", "/"));
        Assert.Contains("kandoo_logo.png", csproj);

        // The owner's file actually exists in the repo (walk-up lookup, same as the other tests).
        var logoPath = P31VectorReplayTests.FindRepositoryFile("assets/brand/kandoo-logo-128.png");
        Assert.True(File.Exists(logoPath), $"brand logo missing at {logoPath}");
    }

    [Fact]
    public void Customer_Login_Color_Pairs_Meet_UI_Quality_Spec_5_2()
    {
        // Pairs as the screen actually uses them (CustomerOtpPage.xaml + DesignTokens.xaml).
        // Body text on background and button text on button need >= 4.5:1 (spec §5.2).
        Assert.True(Contrast("#2B1D0E", "#FFFFFF") >= 4.5, "Ink on White (card text)");
        Assert.True(Contrast("#2B1D0E", "#F5E9C8") >= 4.5, "Ink on Wax (page/locked text)");
        Assert.True(Contrast("#5A4630", "#FFFFFF") >= 4.5, "muted label on White");
        Assert.True(Contrast("#5A4630", "#F5E9C8") >= 4.5, "muted label on Wax");
        Assert.True(Contrast("#9A3B0A", "#FFFFFF") >= 4.5, "Review error text on White");
        Assert.True(Contrast("#FFF8E7", "#2B1D0E") >= 4.5, "Cream on Ink (primary button)");
        Assert.True(Contrast("#2B1D0E", "#F2A900") >= 4.5, "Ink on Honey (honey button)");

        // The computed values must still match the sources — token drift breaks this loudly.
        var tokens = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/Resources/DesignTokens.xaml"));
        Assert.Contains("#F2A900", tokens); // Honey
        Assert.Contains("#2B1D0E", tokens); // Ink
        Assert.Contains("#FFF8E7", tokens); // Cream
        Assert.Contains("#F5E9C8", tokens); // Wax
        Assert.Contains("#9A3B0A", tokens); // Review
        var page = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/CustomerOtpPage.xaml"));
        Assert.Contains("#5A4630", page); // muted label color is hardcoded on this screen

        // M-016 precedence said the board wins, but M-030 §2 (2026-12-07) is the later ruling:
        // EVERY stepper/tab label reaches 4.5:1 with active=primary / others=secondary. The
        // board's inactive-nav gray #8C7B5E (4.11:1 on the white nav bar) is therefore
        // superseded by the secondary token MutedDeep (#5A4630, 8.92:1 on white).
        Assert.Equal("#5A4630", CustomerScreenPalette.Light.NavLabelHex);
        foreach (var screen in new[]
                 {
                     "src/Kandoo.App/CustomerInvoicesPage.xaml",
                     "src/Kandoo.App/CustomerInvoiceDetailPage.xaml",
                 })
        {
            var xaml = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(screen));
            Assert.Contains("{StaticResource NavLabelStyle}", xaml); // shared DesignTokens style (M-030 §2 secondary ramp)
            Assert.DoesNotContain("#756348", xaml); // the spec-driven darkening must not come back
        }
    }

    /// <summary>WCAG 2.x relative-luminance contrast ratio.</summary>
    private static double Contrast(string foreground, string background)
    {
        var (r1, g1, b1) = Rgb(foreground);
        var (r2, g2, b2) = Rgb(background);
        var l1 = Luminance(r1, g1, b1);
        var l2 = Luminance(r2, g2, b2);
        var (hi, lo) = l1 >= l2 ? (l1, l2) : (l2, l1);
        return (hi + 0.05) / (lo + 0.05);
    }

    private static (double R, double G, double B) Rgb(string hex)
    {
        var h = hex.TrimStart('#');
        return (Convert.ToInt32(h[..2], 16) / 255.0,
                Convert.ToInt32(h[2..4], 16) / 255.0,
                Convert.ToInt32(h[4..6], 16) / 255.0);
    }

    private static double Luminance(double r, double g, double b)
    {
        static double Channel(double c) => c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        return 0.2126 * Channel(r) + 0.7152 * Channel(g) + 0.0722 * Channel(b);
    }
}
