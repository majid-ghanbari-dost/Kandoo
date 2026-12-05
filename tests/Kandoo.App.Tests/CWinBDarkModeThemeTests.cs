using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Kandoo.App;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// Dark-mode + board-fidelity gate for the C-WIN-B Windows screens (Products, ProductEditor,
/// Customers, Returns, Settings, Devices, States, Accounting, Receivables).
/// </summary>
/// <remarks>
/// <para>
/// PM-017 item 4 ("dark mode exists only on the Setup page; every other screen needs a verified
/// dark variant with the contrast test") and M-016 ("the board wins") pull in opposite directions,
/// so this file pins both sides:
/// </para>
/// <list type="bullet">
/// <item>light values stay the approved board values, byte for byte, and every themed style keeps
/// its shared base style's font family/size;</item>
/// <item>every <c>AppThemeBinding</c> pair is a known light↔dark pair of the one ladder
/// (<see cref="StorePageTheme"/>), so a screen cannot invent a color or pair two unrelated ones;</item>
/// <item>every text-on-surface pair the screens paint clears WCAG 2.1 §1.4.3 (4.5:1) in light AND
/// dark, and the dark control border clears §1.4.11 (3:1);</item>
/// <item>the dark values C-DESIGN already approved for Setup (PR #100) are reused verbatim, so the
/// two lanes cannot drift into two different dark themes.</item>
/// </list>
/// </remarks>
public sealed class CWinBDarkModeThemeTests
{
    private const string AppRelativePath = "src/Kandoo.App";

    /// <summary>The Windows screens this lane owns (PM-32); the dispatch names all but Receivables.</summary>
    private static readonly string[] OwnedScreens =
    {
        "ProductsPage.xaml",
        "ProductEditorPage.xaml",
        "CustomersPage.xaml",
        "ReturnsPage.xaml",
        "SettingsPage.xaml",
        "DevicesPage.xaml",
        "StatesPage.xaml",
        "AccountingPage.xaml",
        "ReceivablesPage.xaml",
        // Owner round 8 (DEF-04): the dashboard is themed too — it was the screen the owner
        // photographed as unreadable, because it still wore the light-only shared styles.
        "MainPage.xaml"
    };

    private static readonly Regex AppThemeBindingPattern = new(
        @"\{AppThemeBinding\s+Light=(?<light>#[0-9A-Fa-f]{6}),\s*Dark=(?<dark>\{StaticResource\s+(?<darkKey>[A-Za-z0-9]+)\}|#[0-9A-Fa-f]{6})\}",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex NamedColorPattern = new(
        @"<Color\s+x:Key=""(?<key>[A-Za-z0-9]+)"">(?<hex>#[0-9A-Fa-f]{6})</Color>",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex StyleSetterPattern = new(
        @"<Setter\s+Property=""(?<property>[A-Za-z.]+)""\s+Value=""(?<value>[^""]+)""\s*/>",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex ScalarTokenPattern = new(
        @"<(?<kind>x:String|x:Double|maui:Thickness)\s+x:Key=""(?<key>[A-Za-z0-9]+)"">(?<value>[^<]+)</",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex NamedStylePattern = new(
        @"<Style\s+x:Key=""(?<key>[A-Za-z0-9]+)""\s+TargetType=""(?<target>[A-Za-z]+)""(?<rest>[^>]*)>(?<body>.*?)</Style>",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.Singleline);

    /// <summary>
    /// The approved light↔dark pairs. Adding a color to a screen means adding it here, which is the
    /// point: a new pair cannot slip in without a reviewer seeing it in the diff.
    /// </summary>
    private static readonly Dictionary<string, string[]> ApprovedPairs = new(StringComparer.OrdinalIgnoreCase)
    {
        // page, cards, hairlines and the field border
        ["#FFF8E7"] = new[] { "#1F1710", "#FFF8E7" }, // page background, and cream label on the green button
        ["#FFFFFF"] = new[] { "#2A221C", "#FFF8E7", "#FFFFFF" }, // card surface, label on a brand fill
        ["#F0E4C2"] = new[] { "#4A3E31" },
        ["#C9B88E"] = new[] { "#8F7653" },
        // text
        ["#2B1D0E"] = new[] { "#F4EBDD", "#2B1D0E", "#B9AC93" }, // body text, ink on the honey button, placeholder
        ["#5A4630"] = new[] { "#CDBC9F", "#B9AC93", "#6B5A3E" }, // muted-deep text, placeholder, chip fill
        ["#6B5A3E"] = new[] { "#B9AC93" },
        // semantic inline text and fills
        ["#256B43"] = new[] { "#6FD096", "#256B43" },
        ["#9A3B0A"] = new[] { "#F19B6C", "#9A3B0A" },
        ["#F2A900"] = new[] { "#F2A900" },
        // wax surfaces (rows, chips, read-only fields, the selected customer row)
        ["#F5E9C8"] = new[] { "#3D3225" }
    };

    /// <summary>
    /// C-DESIGN's approved Setup dark ladder (PR #100, pinned verbatim in
    /// <c>DesignTokenContrastTests</c>). The C-WIN-B screens must not re-tune these values.
    /// </summary>
    private static readonly Dictionary<string, string> SetupDarkLadder = new(StringComparer.Ordinal)
    {
        ["DarkPage"] = "#1F1710",
        ["DarkCard"] = "#2A221C",
        ["DarkInput"] = "#322820",
        ["DarkBorder"] = "#4A3E31",
        ["DarkText"] = "#F4EBDD",
        ["DarkMuted"] = "#B9AC93",
        ["DarkMutedDeep"] = "#CDBC9F",
        ["DarkReview"] = "#F19B6C",
        ["DarkWax"] = "#3D3225"
    };

    /// <summary>The themed style → shared base style pairs whose metrics must stay identical.</summary>
    private static readonly (string Themed, string Base)[] StylePairs =
    {
        ("ThemedBodyStyle", "BodyStyle"),
        ("ThemedCaptionStyle", "CaptionStyle"),
        ("ThemedDeviceIdStyle", "DeviceIdStyle"),
        ("ThemedTitleStyle", "TitleStyle"),
        ("ThemedSectionTitleStyle", "SectionTitleStyle"),
        ("ThemedAmountStyle", "AmountStyle"),
        ("ThemedInputStyle", "InputStyle"),
        ("ThemedPairingInputStyle", "PairingInputStyle"),
        ("ThemedPrimaryButtonStyle", "PrimaryButtonStyle"),
        ("ThemedSecondaryButtonStyle", "SecondaryButtonStyle"),
        ("ThemedDangerButtonStyle", "DangerButtonStyle"),
        ("ThemedCardStyle", "CardStyle"),
        ("ThemedRowStyle", "RowStyle")
    };

    [Fact]
    public void OwnedScreens_ThemeTheirPageAndMergeTheStoreThemeDictionary()
    {
        foreach (var screen in OwnedScreens)
        {
            var xaml = ReadAppFile(screen);
            Assert.Contains("Source=\"StoreTheme.xaml\"", xaml, StringComparison.Ordinal);
            Assert.Contains(
                "BackgroundColor=\"{AppThemeBinding Light=#FFF8E7, Dark=#1F1710}\"",
                xaml,
                StringComparison.Ordinal);
            Assert.Contains("Style=\"{StaticResource PageStyle}\"", xaml, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void OwnedScreens_HaveNoLightOnlyColorLiteralLeft()
    {
        // Roles that this lane themed. A bare literal here means the screen ignored the theme.
        string[] forbiddenAttributes =
        {
            "BackgroundColor=\"#FFFFFF\"",
            "BackgroundColor=\"#FAF2DC\"",
            "BackgroundColor=\"#FAF5E6\"",
            "BackgroundColor=\"#FFF4D6\"",
            "TextColor=\"#FFFFFF\"",
            "TextColor=\"#5A4630\"",
            "TextColor=\"#9A3B0A\"",
            "PlaceholderColor=\"#5A4630\"",
            "Stroke=\"#F0E4C2\"",
            "Stroke=\"#C9B88E\"",
            "Color=\"#F0E4C2\""
        };

        foreach (var screen in OwnedScreens)
        {
            var xaml = ReadAppFile(screen);
            foreach (var forbidden in forbiddenAttributes)
            {
                Assert.DoesNotContain(forbidden, xaml, StringComparison.Ordinal);
            }

            // The shared (light-only) styles must not be referenced from these screens any more.
            foreach (var sharedStyle in new[] { "BodyStyle", "CaptionStyle", "TitleStyle", "SectionTitleStyle", "AmountStyle", "InputStyle", "PairingInputStyle", "PrimaryButtonStyle", "SecondaryButtonStyle", "DangerButtonStyle", "CardStyle", "RowStyle", "CheckBoxStyle", "DeviceIdStyle" })
            {
                Assert.DoesNotContain($"Style=\"{{StaticResource {sharedStyle}}}\"", xaml, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void EveryAppThemeBinding_IsAnApprovedLightDarkPairOfTheSingleLadder()
    {
        var lightHexes = new HashSet<string>(
            StorePageTheme.Hexes(StorePageThemeLight).Select(Normalize),
            StringComparer.Ordinal);
        var darkHexes = new HashSet<string>(
            StorePageTheme.Hexes(StorePageThemeDark).Select(Normalize),
            StringComparer.Ordinal);

        var namedColors = ReadNamedColors();
        var checkedPairs = 0;

        foreach (var file in OwnedScreens.Append("StoreTheme.xaml"))
        {
            var xaml = ReadAppFile(file);
            foreach (Match match in AppThemeBindingPattern.Matches(xaml))
            {
                var light = Normalize(match.Groups["light"].Value);
                var dark = ResolveDarkValue(match, namedColors);

                Assert.True(light.Length == 7 && light[0] == '#',
                    $"{file}: light side '{match.Groups["light"].Value}' is not a literal #RRGGBB color.");
                Assert.True(lightHexes.Contains(light),
                    $"{file}: light color {light} is not one of the C-WIN-B light board values.");
                Assert.True(darkHexes.Contains(dark),
                    $"{file}: dark color {dark} is not one of the C-WIN-B dark values.");

                Assert.True(
                    ApprovedPairs.TryGetValue(light, out var allowed) &&
                    allowed.Any(candidate => string.Equals(Normalize(candidate), dark, StringComparison.Ordinal)),
                    $"{file}: {light} ↔ {dark} is not an approved theme pair. Add it to ApprovedPairs " +
                    "only if the review says this is the right dark counterpart.");

                checkedPairs++;
            }
        }

        // Guards against a regex that silently matches nothing.
        Assert.True(checkedPairs >= 200, $"Only {checkedPairs} AppThemeBinding pairs were audited — expected the whole C-WIN-B surface.");
    }

    [Fact]
    public void DarkLadder_IsTheSharedApprovedOneAndIsNotRedeclared()
    {
        var sharedTokens = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (Match match in NamedColorPattern.Matches(ReadAppFile("Resources/DesignTokens.xaml")))
        {
            sharedTokens[match.Groups["key"].Value] = match.Groups["hex"].Value;
        }

        // The nine dark keys live in the shared token file since PR #100 merged; the values are the
        // ones C-DESIGN shipped, and this lane must not re-tune them.
        foreach (var (key, expected) in SetupDarkLadder)
        {
            Assert.True(sharedTokens.ContainsKey(key), $"DesignTokens.xaml is missing the shared dark token {key}.");
            Assert.Equal(expected, sharedTokens[key], StringComparer.OrdinalIgnoreCase);
        }

        // And StoreTheme.xaml must not declare them a second time: one ladder, one definition.
        var storeThemeKeys = NamedColorPattern.Matches(ReadAppFile("StoreTheme.xaml"))
            .Select(match => match.Groups["key"].Value)
            .ToHashSet(StringComparer.Ordinal);
        foreach (var sharedKey in sharedTokens.Keys.Where(key => key.StartsWith("Dark", StringComparison.Ordinal)))
        {
            Assert.DoesNotContain(sharedKey, storeThemeKeys);
        }
    }

    [Fact]
    public void StoreThemeNamedColors_MatchTheFrameworkFreeLadder()
    {
        var namedColors = ReadNamedColors();

        // The shared light tokens the screens paint with are the board values the palette publishes.
        (string Key, string Hex)[] light =
        {
            ("Cream", StorePageThemeLight.PageHex),
            ("Ink", StorePageThemeLight.PrimaryTextHex),
            ("Wax", StorePageThemeLight.WaxSurfaceHex),
            ("Honey", StorePageThemeLight.HoneyHex),
            ("Green", StorePageThemeLight.GreenFillHex),
            ("Review", StorePageThemeLight.ReviewFillHex),
            ("Muted", StorePageThemeLight.MutedTextHex),
            ("MutedDeep", StorePageThemeLight.MutedDeepTextHex),
            ("BorderStrong", StorePageThemeLight.FieldBorderHex)
        };
        // The shared dark tokens are the ladder; the three C-WIN-B extras are the only new ones.
        (string Key, string Hex)[] dark =
        {
            ("DarkPage", StorePageThemeDark.PageHex),
            ("DarkCard", StorePageThemeDark.CardHex),
            ("DarkBorder", StorePageThemeDark.CardHairlineHex),
            ("DarkText", StorePageThemeDark.PrimaryTextHex),
            ("DarkMuted", StorePageThemeDark.MutedTextHex),
            ("DarkMutedDeep", StorePageThemeDark.MutedDeepTextHex),
            ("DarkReview", StorePageThemeDark.ReviewInlineTextHex),
            ("DarkWax", StorePageThemeDark.WaxSurfaceHex),
            ("DarkFieldBorder", StorePageThemeDark.FieldBorderHex),
            ("DarkGreenInline", StorePageThemeDark.GreenInlineTextHex),
            ("DarkMutedFill", StorePageThemeDark.MutedFillHex)
        };

        foreach (var (key, hex) in light.Concat(dark))
        {
            Assert.True(namedColors.ContainsKey(key), $"StoreTheme.xaml is missing the color {key}.");
            Assert.Equal(hex, namedColors[key], StringComparer.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void ThemedStyles_KeepTheSharedStyleMetrics()
    {
        var tokens = ReadAppFile("Resources/DesignTokens.xaml");
        var storeTheme = ReadAppFile("StoreTheme.xaml");

        var tokenStyles = ParseStyles(tokens);
        var themedStyles = ParseStyles(storeTheme);
        var tokenValues = ParseScalarTokens(tokens);

        Assert.NotEmpty(tokenStyles);
        Assert.NotEmpty(themedStyles);

        foreach (var (themedKey, baseKey) in StylePairs)
        {
            Assert.True(themedStyles.ContainsKey(themedKey), $"StoreTheme.xaml is missing {themedKey}.");
            Assert.True(tokenStyles.ContainsKey(baseKey), $"DesignTokens.xaml is missing {baseKey}.");

            var themed = ResolveStyle(themedStyles, themedKey);
            var shared = ResolveStyle(tokenStyles, baseKey);

            Assert.Equal(shared.Target, themed.Target);
            foreach (var property in new[] { "FontFamily", "FontSize", "MinimumHeightRequest", "MinimumWidthRequest", "Padding", "FlowDirection" })
            {
                if (shared.Setters.TryGetValue(property, out var rawExpected))
                {
                    var expected = ResolveScalar(rawExpected, tokenValues);
                    Assert.True(themed.Setters.ContainsKey(property),
                        $"{themedKey} dropped {property} from {baseKey}.");
                    Assert.Equal(expected, ResolveScalar(themed.Setters[property], tokenValues), StringComparer.Ordinal);
                }
            }
        }

        // The themed styles must be the ones the screens reference.
        foreach (var (themedKey, _) in StylePairs)
        {
            Assert.Contains($"x:Key=\"{themedKey}\"", storeTheme, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ScreenColorPairs_MeetSpec52InLightAndDark()
    {
        foreach (var (themeName, palette) in new[]
                 {
                     (StorePageTheme.LightName, StorePageThemeLight),
                     (StorePageTheme.DarkName, StorePageThemeDark)
                 })
        {
            var surfaces = new (string Name, string Hex)[]
            {
                ("page", palette.PageHex),
                ("card", palette.CardHex),
                ("wax", palette.WaxSurfaceHex)
            };

            foreach (var (name, hex) in surfaces)
            {
                AssertAtLeast(4.5, palette.PrimaryTextHex, hex, $"{themeName}: body text on {name}");
                AssertAtLeast(4.5, palette.MutedDeepTextHex, hex, $"{themeName}: muted-deep text on {name}");
                AssertAtLeast(4.5, palette.GreenInlineTextHex, hex, $"{themeName}: green amount on {name}");
                AssertAtLeast(4.5, palette.ReviewInlineTextHex, hex, $"{themeName}: review text on {name}");
            }

            AssertAtLeast(4.5, palette.MutedTextHex, palette.CardHex, $"{themeName}: muted text on card");
            AssertAtLeast(4.5, palette.MutedTextHex, palette.PageHex, $"{themeName}: muted text on page");
            AssertAtLeast(4.5, palette.OnFillTextHex, palette.GreenFillHex, $"{themeName}: label on the primary button");
            AssertAtLeast(4.5, palette.OnFillTextHex, palette.ReviewFillHex, $"{themeName}: label on the danger button");
            AssertAtLeast(4.5, palette.OnFillTextHex, palette.MutedFillHex, $"{themeName}: label on the pending chip");
            AssertAtLeast(4.5, palette.OnHoneyTextHex, palette.HoneyHex, $"{themeName}: label on the honey button");
        }

        // The dark field border is a control boundary, so §1.4.11's 3:1 applies.
        AssertAtLeast(3.0, StorePageThemeDark.FieldBorderHex, StorePageThemeDark.CardHex, "dark: field border on card");
        AssertAtLeast(3.0, StorePageThemeDark.FieldBorderHex, StorePageThemeDark.PageHex, "dark: field border on page");

        // Known board fact, pinned on purpose: the light field border #C9B88E is a board value
        // (M-016 board wins) and sits below 3:1 on white. The dark counterpart above clears the bar,
        // so dark mode is NOT allowed to inherit the light shortfall.
        Assert.True(
            UiColorContrast.ComputeContrastRatio(StorePageThemeLight.FieldBorderHex, StorePageThemeLight.CardHex) < 3.0,
            "The light field border is expected to be the board's low-contrast #C9B88E; if this fails the board changed.");
    }

    [Fact]
    public void StorePageTheme_ResolvesPalettesAndThemeNames()
    {
        Assert.Equal(StorePageThemeDark, StorePageTheme.Resolve(true));
        Assert.Equal(StorePageThemeLight, StorePageTheme.Resolve(false));

        Assert.True(StorePageTheme.IsDarkThemeName("dark"));
        Assert.True(StorePageTheme.IsDarkThemeName("  DARK "));
        Assert.False(StorePageTheme.IsDarkThemeName("light"));
        Assert.False(StorePageTheme.IsDarkThemeName(null));
        Assert.False(StorePageTheme.IsDarkThemeName(""));

        Assert.True(StorePageTheme.ContainsHex(StorePageThemeDark, "#1f1710"));
        Assert.True(StorePageTheme.ContainsHex(StorePageThemeLight, "FFFFFF"));
        Assert.False(StorePageTheme.ContainsHex(StorePageThemeLight, "#1F1710"));
        Assert.False(StorePageTheme.ContainsHex(StorePageThemeLight, null));

        Assert.Equal((byte)0x1F, StorePageTheme.Parse("#1F1710").R);
        Assert.Equal((byte)0x10, StorePageTheme.Parse("#1F1710").B);
        Assert.Throws<ArgumentException>(() => StorePageTheme.Parse(" "));

        // The two ladders are different everywhere a page paints a surface or a text color; a
        // "dark" palette that equals the light one would silently disable dark mode.
        Assert.NotEqual(StorePageThemeLight.PageHex, StorePageThemeDark.PageHex);
        Assert.NotEqual(StorePageThemeLight.PrimaryTextHex, StorePageThemeDark.PrimaryTextHex);
        Assert.NotEqual(StorePageThemeLight.GreenInlineTextHex, StorePageThemeDark.GreenInlineTextHex);
        Assert.NotEqual(StorePageThemeLight.ReviewInlineTextHex, StorePageThemeDark.ReviewInlineTextHex);
    }

    [Fact]
    public void OwnedScreenCodeBehind_PaintsOnlyThroughTheThemeHelper()
    {
        foreach (var screen in OwnedScreens)
        {
            var codeBehind = ReadAppFile(Path.ChangeExtension(screen, ".xaml.cs"));

            Assert.DoesNotContain("Color.FromArgb(\"#", codeBehind, StringComparison.Ordinal);
            // "Colors.White/Black/Transparent" — but StoreThemeColors is this lane's own helper.
            Assert.False(
                Regex.IsMatch(codeBehind, @"(?<![A-Za-z])Colors\."),
                $"{screen} still paints a raw MAUI Colors.* value instead of StoreThemeColors.");

            foreach (var sharedColor in new[] { "Ink", "MutedInk", "Green", "Review", "Wax", "DividerCream", "BorderTan", "CardWhite", "UnconfirmedBrown" })
            {
                Assert.DoesNotContain($"StoreSidebarHelper.{sharedColor}", codeBehind, StringComparison.Ordinal);
            }
        }
    }

    private static StoreScreenPalette StorePageThemeLight => StoreScreenPalette.Light;

    private static StoreScreenPalette StorePageThemeDark => StoreScreenPalette.Dark;

    private static void AssertAtLeast(double minimum, string foreground, string background, string what)
    {
        var ratio = UiColorContrast.ComputeContrastRatio(foreground, background);
        Assert.True(ratio >= minimum, $"{what}: {ratio:0.00}:1 (needs {minimum:0.0}:1) for {foreground} on {background}.");
    }

    private static string Normalize(string value)
    {
        var trimmed = value.Trim();
        return trimmed.StartsWith('#') ? trimmed.ToUpperInvariant() : "#" + trimmed.ToUpperInvariant();
    }

    private static string ResolveDarkValue(Match binding, IReadOnlyDictionary<string, string> namedColors)
    {
        var darkKey = binding.Groups["darkKey"];
        if (darkKey.Success)
        {
            Assert.True(
                namedColors.TryGetValue(darkKey.Value, out var hex),
                $"StoreTheme.xaml does not define the color {darkKey.Value}.");
            return Normalize(hex);
        }

        return Normalize(binding.Groups["dark"].Value);
    }

    /// <summary>
    /// Named colors this lane can reference: the shared ladder in Resources/DesignTokens.xaml plus the
    /// three C-WIN-B-only semantics in StoreTheme.xaml. StoreTheme wins on a collision (it must not
    /// collide — the test below fails if it re-defines a shared key).
    /// </summary>
    private static Dictionary<string, string> ReadNamedColors()
    {
        var colors = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in new[] { "Resources/DesignTokens.xaml", "StoreTheme.xaml" })
        {
            foreach (Match match in NamedColorPattern.Matches(ReadAppFile(file)))
            {
                if (file == "StoreTheme.xaml")
                {
                    Assert.False(
                        colors.ContainsKey(match.Groups["key"].Value),
                        $"StoreTheme.xaml re-defines the shared token {match.Groups["key"].Value}; use the DesignTokens value.");
                }

                colors[match.Groups["key"].Value] = match.Groups["hex"].Value;
            }
        }

        return colors;
    }

    private static Dictionary<string, ParsedStyle> ParseStyles(string xaml)
    {
        var styles = new Dictionary<string, ParsedStyle>(StringComparer.Ordinal);
        foreach (Match match in NamedStylePattern.Matches(xaml))
        {
            var body = match.Groups["body"].Value;
            var setters = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (Match setter in StyleSetterPattern.Matches(body))
            {
                setters[setter.Groups["property"].Value] = setter.Groups["value"].Value;
            }

            var rest = match.Groups["rest"].Value;
            var basedOnMatch = Regex.Match(rest, @"BasedOn=""\{StaticResource\s+(?<key>[A-Za-z0-9]+)\}""");
            styles[match.Groups["key"].Value] = new ParsedStyle(
                match.Groups["target"].Value,
                basedOnMatch.Success ? basedOnMatch.Groups["key"].Value : null,
                setters);
        }

        return styles;
    }

    private static ParsedStyle ResolveStyle(IReadOnlyDictionary<string, ParsedStyle> styles, string key)
    {
        var chain = new List<ParsedStyle>();
        string? current = key;
        while (current is not null)
        {
            Assert.True(styles.TryGetValue(current, out var style), $"Style {current} is not defined.");
            chain.Add(style!);
            current = style!.BasedOnKey;
        }

        // Base-most last: own setters win.
        var target = chain[0].Target;
        var merged = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var style in Enumerable.Reverse(chain))
        {
            foreach (var (property, value) in style.Setters)
            {
                merged[property] = value;
            }
        }

        return new ParsedStyle(target, null, merged);
    }

    /// <summary>Numbers/strings/thicknesses declared in DesignTokens.xaml (e.g. FontSizeBody → 16).</summary>
    private static Dictionary<string, string> ParseScalarTokens(string tokensXaml)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (Match match in ScalarTokenPattern.Matches(tokensXaml))
        {
            values[match.Groups["key"].Value] = match.Groups["value"].Value.Trim();
        }

        return values;
    }

    private static string ResolveScalar(string value, IReadOnlyDictionary<string, string> tokenValues)
    {
        var resourceMatch = Regex.Match(value, @"^\{StaticResource\s+(?<key>[A-Za-z0-9]+)\}$");
        if (resourceMatch.Success && tokenValues.TryGetValue(resourceMatch.Groups["key"].Value, out var resolved))
        {
            return resolved;
        }

        return value.Trim();
    }

    private static string ReadAppFile(string relativePath) =>
        File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(Path.Combine(AppRelativePath, relativePath)));

    private sealed record ParsedStyle(string Target, string? BasedOnKey, IReadOnlyDictionary<string, string> Setters);
}
