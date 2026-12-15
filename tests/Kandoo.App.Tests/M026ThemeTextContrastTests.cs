using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// M-026 §2 quality gate: EVERY text colour used on a Kandoo surface must reach WCAG
/// contrast >= 4.5:1 against the background it renders on — in BOTH the light and the
/// dark theme — including helper text and the «اختیاری/الزامی» captions.
///
/// The reported defect: labels such as «نوع کالا» / «قیمت» on the product form used the
/// light-only Ink token (#2B1D0E) with no AppThemeBinding, rendering at ~1.05:1 on the
/// dark card surface, and the custom-field value box was hard-coded Colors.White.
///
/// This file gates three things:
///  1. The concrete foreground/background token pairs the themed UI now relies on, read
///     from src/Kandoo.App/Resources/DesignTokens.xaml so token drift fails the build.
///  2. A XAML usage guard: no page may set a light-only text token (bare
///     TextColor="{StaticResource Ink|Muted|MutedDeep|Green|Review}" or the Ink hex
///     literal) or a light-only Wax background — every one must be an AppThemeBinding.
///  3. A code-behind guard: row builders may not use the light-only StoreSidebarHelper
///     color constants for text, Colors.Black text, or Colors.White surfaces; the
///     theme-aware properties (FieldText/FieldBackground/...) exist for that.
/// </summary>
public sealed class M026ThemeTextContrastTests
{
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2009/xaml";

    private const double MinBodyContrast = 4.5;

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

        // Opaque literal surfaces used inline by the screens.
        map["White"] = "#FFFFFF";
        return map;
    }

    [Fact]
    public void Light_Theme_Text_Token_Pairs_Meet_4_5_To_1()
    {
        var t = LoadTokens();
        foreach (var (fg, bg) in new[]
        {
            ("Ink", "Cream"),          // page body text
            ("Ink", "Wax"),            // body text on wax rows/chips
            ("Ink", "White"),          // card / field text
            ("Ink", "Honey"),          // primary button text (fixed pair, both themes)
            ("Muted", "White"),        // field placeholder text
            ("Muted", "Cream"),        // muted text on page
            ("MutedDeep", "Cream"),    // helper/caption («اختیاری/الزامی») on page
            ("MutedDeep", "White"),    // helper/caption + bottom-nav labels on white
            ("MutedDeep", "Wax"),      // table header text on wax rows
            ("Green", "Cream"),        // amount/status text on page
            ("Green", "White"),        // amount/status text on cards
            ("Review", "Cream"),       // error/status text on page
            ("Review", "White"),       // error/status text on cards
            ("Review", "Wax"),         // error text on wax rows
            ("Cream", "Green"),        // success chip text (fixed pair)
            ("Cream", "Review"),       // danger chip/banner text (fixed pair)
            ("Cream", "Ink"),          // title-bar text on ink (fixed pair)
            ("White", "Green"),        // save-button text (fixed pair)
            ("White", "Review"),       // danger-button text (fixed pair)
            ("White", "MutedDeep"),    // sync-badge text (fixed pair)
        })
        {
            var ratio = Contrast(t[fg], t[bg]);
            Assert.True(ratio >= MinBodyContrast,
                $"light {fg} on {bg} = {ratio:F2}:1 (M-026 requires >= 4.5:1)");
        }
    }

    [Fact]
    public void Dark_Theme_Text_Token_Pairs_Meet_4_5_To_1()
    {
        var t = LoadTokens();
        foreach (var fg in new[] { "DarkText", "DarkMuted", "DarkMutedDeep", "DarkReview", "DarkGreen" })
        {
            foreach (var bg in new[] { "DarkPage", "DarkCard", "DarkInput", "DarkWax" })
            {
                var ratio = Contrast(t[fg], t[bg]);
                Assert.True(ratio >= MinBodyContrast,
                    $"dark {fg} on {bg} = {ratio:F2}:1 (M-026 requires >= 4.5:1)");
            }
        }

        // Fixed-pair buttons stay identical in dark: ink glyphs on honey, cream on review/green.
        Assert.True(Contrast(t["Ink"], t["Honey"]) >= MinBodyContrast, "Ink on Honey (fixed pair)");
        Assert.True(Contrast(t["Cream"], t["Review"]) >= MinBodyContrast, "Cream on Review (fixed pair)");
        Assert.True(Contrast(t["Cream"], t["Green"]) >= MinBodyContrast, "Cream on Green (fixed pair)");
    }

    [Fact]
    public void Helper_And_Optionality_Caption_Pairs_Meet_4_5_To_1_In_Both_Themes()
    {
        var t = LoadTokens();
        foreach (var (fg, bg, theme) in new[]
        {
            // FieldHelperStyle + «اختیاری/الزامی» captions on the product form.
            ("MutedDeep", "White", "light"),      // caption beside a white field
            ("MutedDeep", "Cream", "light"),      // caption on the page
            ("DarkMuted", "DarkInput", "dark"),   // caption beside a dark field
            ("DarkMuted", "DarkCard", "dark"),    // helper on a dark card
            ("DarkMutedDeep", "DarkCard", "dark"),
            ("DarkMutedDeep", "DarkPage", "dark"),
            // Entry placeholders (InputStyle + custom-field rows).
            ("Muted", "White", "light"),
            ("DarkMuted", "DarkInput", "dark"),
        })
        {
            var ratio = Contrast(t[fg], t[bg]);
            Assert.True(ratio >= MinBodyContrast,
                $"{theme} helper/caption {fg} on {bg} = {ratio:F2}:1 (M-026 requires >= 4.5:1)");
        }
    }

    [Fact]
    public void Nav_Label_Pair_Meets_4_5_To_1_In_Both_Themes()
    {
        var t = LoadTokens();
        // NavLabelStyle sits on the white (light) / DarkCard (dark) bottom bar. M-030 §2 moved
        // the dark inactive label from DarkMuted to the secondary ramp (DarkMutedDeep).
        Assert.True(Contrast(t["MutedDeep"], t["White"]) >= MinBodyContrast,
            $"nav label MutedDeep on White = {Contrast(t["MutedDeep"], t["White"]):F2}:1");
        Assert.True(Contrast(t["DarkMutedDeep"], t["DarkCard"]) >= MinBodyContrast,
            $"nav label DarkMutedDeep on DarkCard = {Contrast(t["DarkMutedDeep"], t["DarkCard"]):F2}:1");
    }

    [Fact]
    public void Stepper_Caption_Pairs_Meet_M030_2_In_Both_Themes()
    {
        // M-030 §2 (PO ruling): Setup stepper titles — ACTIVE = primary text colour, every OTHER
        // step (done/upcoming) = secondary text colour; both >= 4.5:1. The stepper row sits on
        // the Setup page surface (Cream / DarkPage). Same rule covers every tab label in the app.
        var t = LoadTokens();
        foreach (var (fg, bg, theme, role) in new[]
        {
            ("Ink", "Cream", "light", "active step (primary)"),
            ("DarkText", "DarkPage", "dark", "active step (primary)"),
            ("MutedDeep", "Cream", "light", "done/upcoming step (secondary)"),
            ("DarkMutedDeep", "DarkPage", "dark", "done/upcoming step (secondary)"),
            ("MutedDeep", "White", "light", "customer tab label (secondary, white nav bar)"),
        })
        {
            var ratio = Contrast(t[fg], t[bg]);
            Assert.True(ratio >= MinBodyContrast,
                $"{theme} stepper/tab {role}: {fg} on {bg} = {ratio:F2}:1 (M-030 §2 requires >= 4.5:1)");
        }

        // The wizard code must actually apply the rule: non-active captions get the secondary
        // colour, the active caption the primary one (the SetStep source is the truth).
        var wizard = File.ReadAllText(
            P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/SetupWizardPage.xaml.cs"), Encoding.UTF8);
        Assert.Contains("ThemedSecondaryText", wizard);
        Assert.Contains("captions[i].TextColor = ThemedSecondaryText;", wizard);
        Assert.Contains("captions[i].TextColor = ThemedBodyText;", wizard); // active step stays primary
    }

    [Fact]
    public void No_Page_Xaml_Uses_Light_Only_Text_Tokens_Or_Wax_Backgrounds()
    {
        var pagesDir = P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/ProductEditorPage.xaml");
        var dir = Path.GetDirectoryName(pagesDir)!;
        var offenders = new List<string>();
        // Light-only text tokens and the Ink literal, when bound WITHOUT AppThemeBinding,
        // render ~1:1 on the dark card ladder — the exact M-026 defect. Fixed pairs
        // (Ink-on-Honey button styles) live in Resources/DesignTokens.xaml, not in pages.
        var bareText = new Regex(
            "TextColor=\"(\\{StaticResource (Ink|Muted|MutedDeep|Green|Review)\\}|#2B1D0E|#5A4630|#6B5A3E)\"",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);
        var bareWax = new Regex(
            "BackgroundColor=\"\\{StaticResource Wax\\}\"",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        foreach (var file in Directory.EnumerateFiles(dir, "*.xaml", SearchOption.TopDirectoryOnly))
        {
            var text = File.ReadAllText(file);
            foreach (Match m in bareText.Matches(text))
                offenders.Add($"{Path.GetFileName(file)}: {m.Value} (needs AppThemeBinding Light/Dark)");
            foreach (Match m in bareWax.Matches(text))
                offenders.Add($"{Path.GetFileName(file)}: {m.Value} (needs AppThemeBinding with DarkWax)");
        }

        Assert.True(offenders.Count == 0,
            "light-only bindings reintroduced:\n" + string.Join('\n', offenders));
    }

    [Fact]
    public void No_Code_Behind_Uses_Light_Only_Text_Or_Surface_Colors()
    {
        var anchor = P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/StoreSidebarHelper.cs");
        var appDir = Path.GetDirectoryName(anchor)!;
        var offenders = new List<string>();
        var forbidden = new[]
        {
            "TextColor = StoreSidebarHelper.Ink",
            "TextColor = StoreSidebarHelper.MutedInk",
            "TextColor = StoreSidebarHelper.Review",
            "TextColor = StoreSidebarHelper.Green",
            "PlaceholderColor = StoreSidebarHelper.MutedInk",
            "PlaceholderColor = StoreSidebarHelper.Ink",
            "TextColor = Colors.Black",
            "BackgroundColor = Colors.White",
        };

        foreach (var file in Directory.EnumerateFiles(appDir, "*.cs", SearchOption.AllDirectories))
        {
            if (Path.GetFileName(file) == "StoreSidebarHelper.cs")
                continue; // theme-aware property definitions live here
            var text = File.ReadAllText(file);
            foreach (var pattern in forbidden)
            {
                if (text.Contains(pattern, StringComparison.Ordinal))
                    offenders.Add($"{Path.GetFileName(file)}: {pattern}");
            }
        }

        Assert.True(offenders.Count == 0,
            "light-only code-behind colors reintroduced (use FieldText/FieldBackground/SecondaryText/" +
            "StatusReview/StatusGreen/CardSurface/WaxSurface/PageSurface):\n" + string.Join('\n', offenders));
    }

    [Fact]
    public void RuntimeColorHelper_UsesTheUsersSelectedTheme_NotTheOperatingSystemTheme()
    {
        var helper = File.ReadAllText(
            P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/StoreSidebarHelper.cs"));
        var theme = File.ReadAllText(
            P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/KandooTheme.cs"));

        Assert.Contains("KandooTheme.Current() == AppTheme.Dark", helper, StringComparison.Ordinal);
        Assert.DoesNotContain("Application.Current?.RequestedTheme == AppTheme.Dark", helper, StringComparison.Ordinal);
        Assert.Contains("current.UserAppTheme == AppTheme.Unspecified ? AppTheme.Light : current.UserAppTheme", theme, StringComparison.Ordinal);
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
