using System.Collections.Generic;
using System.Text.RegularExpressions;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// UI-QUALITY-SPEC §5.2 (the bar document for every Kandoo screen): an automated contrast
/// test over the design-token color pairs — at least 4.5:1 for body text and at least 3:1
/// for large text and icons — for light AND dark.
///
/// Scope of this file (non-UI, test-only):
///  * Light pairs are read from the real token file (<c>src/Kandoo.App/Resources/DesignTokens.xaml</c>)
///    so renaming or re-hexing a token breaks this test loudly instead of silently passing.
///    Main carries light tokens only; the dark token keys land with the owner-approved palette.
///  * Dark pairs use the M-016 C-DESIGN dark derivation (PR #100), verbatim. The boards
///    define no dark values, so this palette is the enforced contrast contract for dark
///    consumers. It is pending owner review; changing a dark value means changing this test
///    deliberately, never by accident. When <c>Dark*</c> keys land in DesignTokens.xaml,
///    replace the literals below with token-file reads.
///  * Measured known-failure, pinned on purpose: Honey <c>#F2A900</c> on Cream
///    <c>#FFF8E7</c> is 1.90:1 and must never be used for text (fill/accent only, with
///    dark text on it). This test keeps that measured fact visible; it does not bless it.
///  * Also measured and deliberately NOT asserted: <c>Green #256B43</c> on the dark page
///    ladder (2.75 / 2.43 / 2.23 / 1.94:1 on DarkPage/DarkCard/DarkInput/DarkWax) is below
///    the 3:1 non-text bar for the done-step check circle on dark surfaces. Fixing it is an
///    owner decision (candidate derived dark green ≈ #3F8A5F → 4.22/3.73:1), not a silent
///    test edit. Tracked as an owner review item on the dark palette.
/// </summary>
public sealed class DesignTokenContrastTests
{
    private static readonly Regex ColorTokenPattern =
        new("<Color x:Key=\"(?<key>[A-Za-z0-9]+)\">(?<hex>#[0-9A-Fa-f]{6})</Color>",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>Body-text pairs from the token file; every entry must meet §5.2's 4.5:1 bar.</summary>
    [Theory]
    [InlineData("Ink", "Cream")]       // page body text
    [InlineData("Ink", "Wax")]         // card / input text
    [InlineData("Ink", "Honey")]       // honey button text (identical in both themes)
    [InlineData("Cream", "Ink")]       // title-bar text on ink (spec §1)
    [InlineData("Cream", "Review")]    // demo banner / danger button text
    [InlineData("Cream", "Green")]     // primary button text
    [InlineData("Muted", "Cream")]     // secondary/muted text
    [InlineData("Muted", "Wax")]       // muted text on card rows
    [InlineData("Review", "Cream")]    // error text (board: Review token)
    [InlineData("Review", "Wax")]      // error text on card rows
    [InlineData("Green", "Cream")]     // amount text (AmountStyle)
    [InlineData("Green", "Wax")]       // amount text on card rows
    public void Light_Text_Pairs_Meet_Spec_5_2_Body_Bar(string foregroundToken, string backgroundToken)
    {
        var tokens = LoadTokens();
        var ratio = Contrast(Token(tokens, foregroundToken), Token(tokens, backgroundToken));
        Assert.True(ratio >= 4.5,
            $"{foregroundToken} on {backgroundToken} = {ratio:0.00}:1 — spec §5.2 requires >= 4.5:1 for body text.");
    }

    /// <summary>Graphic pairs from the token file; §5.2's 3:1 bar for large text and icons.</summary>
    [Theory]
    [InlineData("Ink", "Honey")]       // glyphs on the honey button
    [InlineData("Cream", "Green")]     // check glyph on the green primary button
    [InlineData("Green", "Cream")]     // status icons on the page
    [InlineData("Green", "Wax")]       // status icons on cards
    [InlineData("Cream", "Review")]    // glyphs on Review surfaces
    [InlineData("Muted", "Cream")]     // muted icons on the page
    public void Light_Large_And_Icon_Pairs_Meet_Spec_5_2_NonText_Bar(string foregroundToken, string backgroundToken)
    {
        var tokens = LoadTokens();
        var ratio = Contrast(Token(tokens, foregroundToken), Token(tokens, backgroundToken));
        Assert.True(ratio >= 3.0,
            $"{foregroundToken} on {backgroundToken} = {ratio:0.00}:1 — spec §5.2 requires >= 3:1 for large text and icons.");
    }

    /// <summary>Light token values used by this test exist in the file (drift trips the parse above).</summary>
    [Fact]
    public void Light_Tokens_Used_Here_Exist_In_DesignTokens_Xaml()
    {
        var tokens = LoadTokens();
        foreach (var key in new[] { "Honey", "Ink", "Cream", "Wax", "Green", "Review", "Muted" })
        {
            Assert.True(tokens.ContainsKey(key),
                $"DesignTokens.xaml is missing token '{key}'. Token drift must fail this test deliberately.");
        }
    }

    /// <summary>Dark body-text pairs (M-016 C-DESIGN dark derivation — see class remarks).</summary>
    [Fact]
    public void Dark_Text_Pairs_Meet_Spec_5_2_Body_Bar()
    {
        var pairs = new (string Fg, string Bg, string Name)[]
        {
            ("#F4EBDD", "#1F1710", "DarkText on DarkPage"),
            ("#F4EBDD", "#2A221C", "DarkText on DarkCard"),
            ("#F4EBDD", "#322820", "DarkText on DarkInput"),
            ("#F4EBDD", "#3D3225", "DarkText on DarkWax"),
            ("#B9AC93", "#1F1710", "DarkMuted on DarkPage"),
            ("#B9AC93", "#2A221C", "DarkMuted on DarkCard"),
            ("#B9AC93", "#322820", "DarkMuted on DarkInput"),
            ("#B9AC93", "#3D3225", "DarkMuted on DarkWax (inactive stepper)"),
            ("#CDBC9F", "#1F1710", "DarkMutedDeep on DarkPage"),
            ("#CDBC9F", "#2A221C", "DarkMutedDeep on DarkCard"),
            ("#CDBC9F", "#322820", "DarkMutedDeep on DarkInput"),
            ("#F19B6C", "#2A221C", "DarkReview on DarkCard"),
            ("#F19B6C", "#322820", "DarkReview on DarkInput"),
            ("#F19B6C", "#1F1710", "DarkReview on DarkPage"),
        };

        foreach (var (fg, bg, name) in pairs)
        {
            var ratio = Contrast(fg, bg);
            Assert.True(ratio >= 4.5, $"{name} = {ratio:0.00}:1 — spec §5.2 requires >= 4.5:1 for body text.");
        }
    }

    /// <summary>Dark icon/large-text pairs; §5.2's 3:1 bar (honey accent and button glyphs).</summary>
    [Fact]
    public void Dark_Large_And_Icon_Pairs_Meet_Spec_5_2_NonText_Bar()
    {
        var pairs = new (string Fg, string Bg, string Name)[]
        {
            ("#F2A900", "#1F1710", "Honey on DarkPage"),
            ("#F2A900", "#2A221C", "Honey on DarkCard"),
            ("#F2A900", "#322820", "Honey on DarkInput"),
            ("#2B1D0E", "#F2A900", "Ink on Honey (both themes)"),
        };

        foreach (var (fg, bg, name) in pairs)
        {
            var ratio = Contrast(fg, bg);
            Assert.True(ratio >= 3.0, $"{name} = {ratio:0.00}:1 — spec §5.2 requires >= 3:1 for large text and icons.");
        }
    }

    /// <summary>Honey on Cream is a measured 1.90:1 — fill/accent only, never body or icon text.</summary>
    [Fact]
    public void Honey_On_Cream_Stays_Below_The_Text_Bar_And_Keeps_Its_Fill_Only_Role()
    {
        var tokens = LoadTokens();
        var ratio = Contrast(Token(tokens, "Honey"), Token(tokens, "Cream"));
        Assert.True(ratio < 4.5,
            $"Honey on Cream = {ratio:0.00}:1. This pair is a fill/accent with dark text on it — never text. " +
            "If a token change makes it pass, review the usage rule instead of deleting this test.");
    }

    private static Dictionary<string, string> LoadTokens()
    {
        var path = P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/Resources/DesignTokens.xaml");
        var text = File.ReadAllText(path);
        var tokens = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (Match match in ColorTokenPattern.Matches(text))
        {
            tokens[match.Groups["key"].Value] = match.Groups["hex"].Value.ToUpperInvariant();
        }

        if (tokens.Count == 0)
        {
            throw new InvalidOperationException($"No <Color> tokens parsed from {path} — the token file format changed.");
        }

        return tokens;
    }

    private static string Token(IReadOnlyDictionary<string, string> tokens, string key) =>
        tokens.TryGetValue(key, out var value)
            ? value
            : throw new InvalidOperationException($"DesignTokens.xaml is missing token '{key}'. Token drift must fail this test deliberately.");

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
