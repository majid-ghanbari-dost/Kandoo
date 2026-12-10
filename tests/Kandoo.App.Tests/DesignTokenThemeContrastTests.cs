using System.Globalization;
using System.Xml.Linq;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// Spec §5.2 quality-gate test over the design-token color pairs in
/// src/Kandoo.App/Resources/DesignTokens.xaml — LIGHT and DARK (M-016 keeps dark mode).
/// Body text pairs must reach >= 4.5:1; large text (>= 18 px bold) and icons >= 3:1.
/// Token values are read from the XAML so token drift fails here, not on screen.
/// </summary>
public sealed class DesignTokenThemeContrastTests
{
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2009/xaml";

    private static Dictionary<string, string> LoadTokens()
    {
        var path = P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/Resources/DesignTokens.xaml");
        var doc = XDocument.Load(path);
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var element in doc.Root!.Elements())
        {
            var key = (string?)element.Attribute(X + "Key");
            if (key is not null && element.Name.LocalName == "Color")
                map[key] = element.Value.Trim();
        }

        // Opaque surfaces used inline by the screens (white cards/inputs).
        map["White"] = "#FFFFFF";
        return map;
    }

    [Fact]
    public void Light_Body_Text_Pairs_Meet_4_5_To_1()
    {
        var t = LoadTokens();
        foreach (var (fg, bg) in new[]
        {
            ("Ink", "Cream"),        // page body text
            ("Ink", "Wax"),          // body text on wax rows
            ("Ink", "White"),        // card / input text
            ("Ink", "Honey"),        // primary button & warning chip
            ("Review", "White"),     // error text on input
            ("Review", "Cream"),     // error text on page
            ("Review", "Wax"),       // error text on wax
            ("Muted", "White"),      // placeholder / subtitle
            ("Muted", "Cream"),      // subtitle on page
            ("MutedDeep", "Cream"),  // footer / subtitle (spec §2 #5A4630)
            ("MutedDeep", "White"),  // footer on card surfaces
            ("Green", "White"),      // Amount large text on cards
            ("Green", "Cream"),      // Amount large text on page
            ("Cream", "Green"),      // success chip / done check
            ("Cream", "Review"),     // danger button / banner / danger chip
            ("Cream", "Ink"),        // title bar text on ink (spec §1)
        })
        {
            var ratio = Contrast(t[fg], t[bg]);
            Assert.True(ratio >= 4.5, $"{fg} on {bg} = {ratio:F2}:1 (needs >= 4.5:1)");
        }
    }

    [Fact]
    public void Dark_Body_Text_Pairs_Meet_4_5_To_1()
    {
        var t = LoadTokens();
        foreach (var key in new[]
        {
            "DarkPage", "DarkCard", "DarkInput", "DarkBorder",
            "DarkText", "DarkMuted", "DarkMutedDeep", "DarkReview", "DarkWax", "DarkGreen",
        })
        {
            Assert.True(t.ContainsKey(key), $"dark token {key} missing from DesignTokens.xaml");
        }

        foreach (var (fg, bg) in new[]
        {
            ("DarkText", "DarkPage"),
            ("DarkText", "DarkCard"),
            ("DarkText", "DarkInput"),
            ("DarkText", "DarkWax"),
            ("DarkMuted", "DarkPage"),
            ("DarkMuted", "DarkCard"),
            ("DarkMuted", "DarkInput"),
            ("DarkMuted", "DarkWax"),      // placeholder in dark wax rows
            ("DarkMutedDeep", "DarkWax"),  // helper text on dark wax cards
            ("DarkGreen", "DarkCard"),     // amount/inline success text on cards
            ("DarkGreen", "DarkPage"),
            ("DarkGreen", "DarkWax"),
            ("DarkGreen", "DarkInput"),
            ("DarkMutedDeep", "DarkPage"),
            ("DarkMutedDeep", "DarkCard"),
            ("DarkMutedDeep", "DarkInput"),
            ("DarkReview", "DarkCard"),
            ("DarkReview", "DarkInput"),
            ("DarkReview", "DarkPage"),   // border vs page
            ("Ink", "Honey"),        // primary button is identical in both themes
            ("Cream", "Green"),      // done check / success chip
            ("Cream", "Review"),     // danger button / danger chip
        })
        {
            var ratio = Contrast(t[fg], t[bg]);
            Assert.True(ratio >= 4.5, $"{fg} on {bg} = {ratio:F2}:1 (needs >= 4.5:1)");
        }
    }

    [Fact]
    public void Large_Text_And_Icons_Meet_3_To_1_In_Both_Themes()
    {
        var t = LoadTokens();
        foreach (var (fg, bg, theme) in new[]
        {
            ("Ink", "Cream", "light"),
            ("Ink", "White", "light"),
            ("Green", "Cream", "light"),
            ("MutedDeep", "Cream", "light"),
            ("DarkText", "DarkPage", "dark"),
            ("DarkText", "DarkCard", "dark"),
            ("Honey", "DarkCard", "dark"),    // honey accent / indicator on card
            ("Honey", "DarkPage", "dark"),
            ("Honey", "DarkInput", "dark"),
            ("DarkReview", "DarkCard", "dark"),
            ("DarkBorder", "DarkCard", "dark"),   // card/row border vs surface (WCAG 1.4.11)
            ("DarkBorder", "DarkInput", "dark"),  // input border vs surface
            ("DarkBorder", "DarkWax", "dark"),    // border vs shared wax-style dark surface
            ("DarkBorder", "DarkPage", "dark"),   // border vs page
        })
        {
            var ratio = Contrast(t[fg], t[bg]);
            Assert.True(ratio >= 3.0, $"{fg} on {bg} ({theme}) = {ratio:F2}:1 (needs >= 3:1)");
        }
    }

    [Fact]
    public void Forbidden_White_On_Cream_Pair_Stays_Unusable()
    {
        var t = LoadTokens();
        // Spec §1: white text on cream is forbidden. Guard that it cannot pass even the
        // large-text bar, so the title bar cannot regress to it.
        Assert.True(Contrast("#FFFFFF", t["Cream"]) < 3.0,
            $"white on cream = {Contrast("#FFFFFF", t["Cream"]):F2}:1 — below the 3:1 floor; never use it");
        Assert.True(Contrast(t["Cream"], t["Ink"]) >= 4.5,
            "the allowed §1 pair is ink background with cream text");
        Assert.True(Contrast(t["Ink"], t["Cream"]) >= 4.5,
            "the allowed §1 pair is cream background with ink text");
    }

    private static double Contrast(string first, string second)
    {
        static double Luminance(string hex)
        {
            var value = hex.Trim();
            static double Linear(double channel) =>
                channel <= 0.04045 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);

            static double Channel(string text, int index) =>
                Linear(int.Parse(text.Substring(index, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255d);

            if (value.StartsWith('#') && value.Length == 7)
            {
                return 0.2126 * Channel(value, 1) + 0.7152 * Channel(value, 3) + 0.0722 * Channel(value, 5);
            }

            throw new ArgumentException($"Unsupported color literal: {hex}");
        }

        var a = Luminance(first);
        var b = Luminance(second);
        var high = Math.Max(a, b);
        var low = Math.Min(a, b);
        return (high + 0.05) / (low + 0.05);
    }
}
