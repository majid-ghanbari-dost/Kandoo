using System.Text.RegularExpressions;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// PO Android test 2026-12-21 (PM): unreadable text on a same-colour background in the dark theme
/// (cream «قیمت ناقص» chip on a cream fill) and a light bar over a dark page must not return.
/// 1) WCAG contrast of every text/fill token pair the phone pages use, in BOTH themes.
/// 2) Source pin: a phone page may not fill a surface with a light-only constant, because its
///    text colour follows the theme.
/// </summary>
public sealed class AndroidThemeContrastTests
{
    // Light tokens (StoreSidebarHelper) and dark tokens (Resources/DesignTokens.xaml fallbacks).
    private const string Ink = "#2B1D0E";
    private const string Cream = "#FFF8E7";
    private const string Wax = "#F5E9C8";
    private const string White = "#FFFFFF";
    private const string Honey = "#F2A900";
    private const string MutedInk = "#5A4630";
    private const string UnconfirmedBrown = "#6B5A3E";
    private const string Green = "#256B43";
    private const string Review = "#9A3B0A";
    private const string DarkCard = "#2A221C";
    private const string DarkPage = "#1F1710";
    private const string DarkInput = "#322820";
    private const string DarkText = "#F4EBDD";
    private const string DarkMuted = "#B9AC93";
    private const string DarkMutedDeep = "#CDBC9F";
    private const string DarkWax = "#3D3225";
    private const string DarkReview = "#F19B6C";
    private const string DarkGreen = "#6FD096";

    public static IEnumerable<object[]> TextOnFillPairs() =>
    [
        // light theme
        ["light: field text on card", Ink, White],
        ["light: field text on page", Ink, Cream],
        ["light: unselected chip", Ink, Wax],
        ["light: selected chip", Ink, Honey],
        ["light: secondary text on card", MutedInk, White],
        ["light: placeholder on field", UnconfirmedBrown, White],
        ["light: amount on card", Green, White],
        ["light: review status on card", Review, White],
        ["light: bottom bar active tab", Ink, Honey],
        ["light/dark: bottom bar inactive tab", Cream, Ink],
        ["light/dark: offline banner", Cream, Review],
        // dark theme
        ["dark: field text on card", DarkText, DarkCard],
        ["dark: field text on page", DarkText, DarkPage],
        ["dark: field text on input", DarkText, DarkInput],
        ["dark: unselected chip", DarkText, DarkWax],
        ["dark: selected chip", Ink, Honey],
        ["dark: secondary text on card", DarkMutedDeep, DarkCard],
        ["dark: placeholder on input", DarkMuted, DarkInput],
        ["dark: amount on card", DarkGreen, DarkCard],
        ["dark: review status on card", DarkReview, DarkCard],
    ];

    [Theory]
    [MemberData(nameof(TextOnFillPairs))]
    public void Text_Fill_Pairs_Meet_Wcag_AA(string name, string foreground, string background)
    {
        var ratio = ContrastRatio(foreground, background);
        Assert.True(ratio >= 4.5, $"{name}: contrast {ratio:F2}:1 is below 4.5:1 ({foreground} on {background})");
    }

    [Fact]
    public void Phone_Pages_Never_Fill_A_Surface_With_A_Light_Only_Constant()
    {
        var anchor = P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/Platforms/Android/AndroidStoreMorePage.cs");
        var folder = Path.GetDirectoryName(anchor)!;
        // A BackgroundColor assignment (same line only) that uses a light-only constant (Wax,
        // CardWhite, Cream) instead of the theme-aware WaxSurface / CardSurface / PageSurface.
        // The match stops at the end of the line, a comma or a semicolon so that a TextColor on
        // the NEXT property line is never mistaken for the fill.
        var lightOnlyFill = new Regex(
            @"BackgroundColor\s*=[^;,\n]*StoreSidebarHelper\.(Wax|CardWhite|Cream)\b(?!Surface)",
            RegexOptions.CultureInvariant);
        var offenders = new List<string>();
        foreach (var file in Directory.EnumerateFiles(folder, "*.cs"))
        {
            var text = File.ReadAllText(file).Replace("\r\n", "\n");
            foreach (var match in lightOnlyFill.Matches(text).Cast<Match>())
            {
                offenders.Add($"{Path.GetFileName(file)}: {match.Value.Trim()}");
            }
        }

        Assert.True(offenders.Count == 0, "Light-only fills on phone pages: " + string.Join(" | ", offenders));
    }

    private static double ContrastRatio(string foregroundHex, string backgroundHex)
    {
        var a = RelativeLuminance(foregroundHex);
        var b = RelativeLuminance(backgroundHex);
        var lighter = Math.Max(a, b);
        var darker = Math.Min(a, b);
        return (lighter + 0.05) / (darker + 0.05);
    }

    private static double RelativeLuminance(string hex)
    {
        static double Channel(int value)
        {
            var s = value / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }

        var r = Convert.ToInt32(hex.Substring(1, 2), 16);
        var g = Convert.ToInt32(hex.Substring(3, 2), 16);
        var b = Convert.ToInt32(hex.Substring(5, 2), 16);
        return 0.2126 * Channel(r) + 0.7152 * Channel(g) + 0.0722 * Channel(b);
    }
}
