using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Kandoo.App;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// Board-fidelity register for the C-WIN-B Windows screens: every light color a screen paints must
/// exist in that screen's approved board (<c>docs/design/*.dc.html</c>), or be listed below with the
/// reason it does not and the decision that owns it.
/// </summary>
/// <remarks>
/// <para>
/// M-016 makes the board the specification, and the dispatch for this round asks for the audit to
/// <em>record exact board deltas</em> rather than to silently re-paint screens. This file is that
/// record, executable: the audit found three colors that a screen paints and its board never draws
/// (the other unboarded surfaces the round-1 audit found — the `#FAF2DC`/`#FAF5E6`/`#FFF4D6` washes
/// and the Products «عملیات» column/refresh button — were removed under comment 7304879793 instead of
/// registered), each remaining one is registered with its reason, and any new one fails the build
/// until somebody decides.
/// </para>
/// <para>
/// Colors are collected from the real sources: the xaml <c>AppThemeBinding Light=#...</c> literals,
/// the <c>{StaticResource X}</c> design tokens those screens still reference, and the semantic
/// palette entries the code-behind paints through <see cref="StorePageTheme"/>. Boards are read the
/// same way, normalizing <c>#fff</c> to <c>#FFFFFF</c>.
/// </para>
/// </remarks>
public sealed class CWinBBoardDeltaRegisterTests
{
    private const string AppRelativePath = "src/Kandoo.App";
    private const string PlanRelativePath = "tools/screenshots/cwinb-screens.json";

    /// <summary>
    /// The exact deltas the audit found, with the reason each one exists. Keep the reason: the next
    /// reviewer must be able to tell an approved screen invention from an accidental color.
    /// </summary>
    private static readonly Dictionary<string, string> RegisteredDeltas = new(StringComparer.OrdinalIgnoreCase)
    {
        ["#256B43"] =
            "Brand Green token, painted for amounts/availability states that the cited board does not have to " +
            "draw (Customers' totals, Returns' queue counts, States' retry copy). Same token the boards use where " +
            "they do show it (Products 256B43). Not a palette invention.",
        ["#9A3B0A"] =
            "Brand Review token, painted for error/outstanding states the cited board does not draw. Same token the " +
            "boards use where they do show it (Products/Devices/States 9A3B0A). Not a palette invention.",
        ["#F0E4C2"] =
            "Hairline: list-row dividers on Devices (its board keeps the rows inside one wax block) and the " +
            "panel edge on the dashboard, whose only reference is the brand sheet Main.dc.html and which " +
            "therefore uses the same hairline the screen boards draw.",
        ["#C9B88E"] =
            "BorderStrong control border on the dashboard's tiles and panels. The dashboard has no layout " +
            "board (Main.dc.html is the brand sheet: palette + typography), so its tile edges use the shared " +
            "control-border token every screen board draws instead of inventing a value."
    };

    private static readonly Regex LightBindingPattern = new(
        @"Light=(?<hex>#[0-9A-Fa-f]{6})\b",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex TokenReferencePattern = new(
        @"(?:BackgroundColor|TextColor|Stroke|Color|PlaceholderColor)=""\{StaticResource\s+(?<key>[A-Za-z0-9]+)\}""",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex CodeBehindPalettePattern = new(
        @"StoreThemeColors\.(?<property>[A-Za-z]+)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex HexPattern = new(
        @"#(?<hex>[0-9A-Fa-f]{6}|[0-9A-Fa-f]{3})\b",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex TokenColorPattern = new(
        @"<Color\s+x:Key=""(?<key>[A-Za-z0-9]+)"">(?<hex>#[0-9A-Fa-f]{6})</Color>",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>Semantic palette entries the screens paint from code-behind, resolved on the light ladder.</summary>
    private static readonly Dictionary<string, Func<StoreScreenPalette, string>> CodeBehindColors = new(StringComparer.Ordinal)
    {
        ["PrimaryText"] = p => p.PrimaryTextHex,
        ["MutedDeepText"] = p => p.MutedDeepTextHex,
        ["MutedText"] = p => p.MutedTextHex,
        ["WaxSurface"] = p => p.WaxSurfaceHex,
        ["GreenInlineText"] = p => p.GreenInlineTextHex,
        ["ReviewInlineText"] = p => p.ReviewInlineTextHex,
        ["CardHairline"] = p => p.CardHairlineHex,
        ["FieldBorder"] = p => p.FieldBorderHex,
        ["Card"] = p => p.CardHex,
        ["Honey"] = p => p.HoneyHex,
        ["Page"] = p => p.PageHex,
        ["GreenFill"] = p => p.GreenFillHex,
        ["ReviewFill"] = p => p.ReviewFillHex,
        ["OnFillText"] = p => p.OnFillTextHex,
        ["OnHoneyText"] = p => p.OnHoneyTextHex,
        ["MutedFill"] = p => p.MutedFillHex
    };

    [Fact]
    public void EveryColorAScreenPaints_IsOnItsBoardOrARegisteredDelta()
    {
        var tokenColors = ReadTokenColors();
        var themedStyleColors = ReadThemedStyleColors();
        var used = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var screen in ReadPlanScreens())
        {
            var painted = ReadPaintedColors(screen.Page, tokenColors, themedStyleColors);
            Assert.NotEmpty(painted);

            var boardColors = screen.Boards
                .SelectMany(board => ReadBoardColors(board))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var color in painted)
            {
                if (boardColors.Contains(color))
                {
                    continue;
                }

                Assert.True(
                    RegisteredDeltas.ContainsKey(color),
                    $"{screen.Id} paints {color}, which none of its boards ({string.Join(", ", screen.Boards)}) draw. " +
                    "Either move the screen back to the board value or register the delta with a reason in " +
                    nameof(RegisteredDeltas) + ".");

                if (!used.TryGetValue(color, out var screens))
                {
                    used[color] = screens = new List<string>();
                }

                screens.Add(screen.Id);
            }
        }
    }

    [Fact]
    public void RegisteredDeltas_AreRealAndStillUsed()
    {
        var tokenColors = ReadTokenColors();
        var themedStyleColors = ReadThemedStyleColors();
        var screens = ReadPlanScreens().ToList();

        foreach (var (color, reason) in RegisteredDeltas)
        {
            Assert.False(string.IsNullOrWhiteSpace(reason), $"the delta {color} needs a written reason.");
            Assert.True(reason.Length > 40, $"the delta {color} needs a reason a reviewer can act on.");

            var paintedBy = screens
                .Where(screen => ReadPaintedColors(screen.Page, tokenColors, themedStyleColors).Contains(color, StringComparer.OrdinalIgnoreCase))
                .Select(screen => screen.Id)
                .ToList();

            Assert.True(paintedBy.Count > 0, $"the registered delta {color} is no longer painted by any screen — delete the entry.");

            // A registered delta must actually be a delta for at least one of the screens that paints it.
            var isDeltaSomewhere = paintedBy.Any(id =>
            {
                var screen = screens.Single(s => s.Id == id);
                return !screen.Boards
                    .SelectMany(ReadBoardColors)
                    .Contains(color, StringComparer.OrdinalIgnoreCase);
            });

            Assert.True(isDeltaSomewhere, $"the registered delta {color} is on every board that uses it — it is not a delta any more.");
        }
    }

    [Fact]
    public void LightPaletteIsBoardDerived_AndDarkDiffersOnEveryStructuralRole()
    {
        // The palette itself must be board-derived: every light value this lane publishes has to come
        // from at least one approved board, otherwise "the board wins" is a slogan.
        var designDirectory = Path.GetDirectoryName(
            P31VectorReplayTests.FindRepositoryFile(Path.Combine("docs", "design", "Products.dc.html")))!;
        var boardColors = Directory
            .EnumerateFiles(designDirectory, "*.dc.html")
            .SelectMany(ReadBoardColors)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var light = StoreScreenPalette.Light;
        foreach (var hex in StorePageTheme.Hexes(light).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (RegisteredDeltas.ContainsKey(hex))
            {
                continue;
            }

            Assert.True(boardColors.Contains(hex), $"the light palette value {hex} is in no approved board.");
        }

        // Dark mode must be a real counterpart: every structural role changes value. Only the brand
        // fills stay identical, because their labels are pinned to keep 4.5:1 on them in both themes.
        var dark = StoreScreenPalette.Dark;
        var structuralRoles = new (string Role, string Light, string Dark)[]
        {
            ("page", light.PageHex, dark.PageHex),
            ("card", light.CardHex, dark.CardHex),
            ("card hairline", light.CardHairlineHex, dark.CardHairlineHex),
            ("field border", light.FieldBorderHex, dark.FieldBorderHex),
            ("primary text", light.PrimaryTextHex, dark.PrimaryTextHex),
            ("muted-deep text", light.MutedDeepTextHex, dark.MutedDeepTextHex),
            ("muted text", light.MutedTextHex, dark.MutedTextHex),
            ("wax surface", light.WaxSurfaceHex, dark.WaxSurfaceHex),
            ("green inline text", light.GreenInlineTextHex, dark.GreenInlineTextHex),
            ("review inline text", light.ReviewInlineTextHex, dark.ReviewInlineTextHex),
            ("muted fill", light.MutedFillHex, dark.MutedFillHex)
        };

        foreach (var (role, lightHex, darkHex) in structuralRoles)
        {
            Assert.NotEqual(lightHex, darkHex);
            Assert.NotEqual("#000000", darkHex);
            Assert.True(
                UiColorContrast.ComputeContrastRatio(darkHex, dark.PageHex) >= 1.0,
                $"dark {role} ({darkHex}) must be a parseable color on the dark page");
        }

        Assert.Equal(light.HoneyHex, dark.HoneyHex);
        Assert.Equal(light.OnHoneyTextHex, dark.OnHoneyTextHex);
        Assert.Equal(light.GreenFillHex, dark.GreenFillHex);
        Assert.Equal(light.ReviewFillHex, dark.ReviewFillHex);
    }

    private static readonly Regex StyleReferencePattern = new(
        @"Style=""\{StaticResource (?<key>Themed[A-Za-z]+)\}""",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex StyleBlockPattern = new(
        @"<Style\s+x:Key=""(?<key>[A-Za-z0-9]+)""(?<attrs>[^>]*)>(?<body>.*?)</Style>",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.Singleline);

    /// <summary>
    /// Light colours a themed style paints, following <c>BasedOn</c> chains. Without this the register
    /// would only see colours written inline on an element and would silently skip every colour a
    /// screen inherits from <c>StoreTheme.xaml</c> — which is most of the dashboard.
    /// </summary>
    private static Dictionary<string, HashSet<string>> ReadThemedStyleColors()
    {
        var xaml = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(Path.Combine(AppRelativePath, "StoreTheme.xaml")));
        var blocks = StyleBlockPattern.Matches(xaml)
            .ToDictionary(
                match => match.Groups["key"].Value,
                match => (Attrs: match.Groups["attrs"].Value, Body: match.Groups["body"].Value));

        var resolved = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        HashSet<string> Resolve(string key, HashSet<string>? visiting = null)
        {
            if (resolved.TryGetValue(key, out var cached))
            {
                return cached;
            }

            visiting ??= new HashSet<string>(StringComparer.Ordinal);
            if (!visiting.Add(key) || !blocks.TryGetValue(key, out var block))
            {
                return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            }

            var colors = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match match in LightBindingPattern.Matches(block.Body))
            {
                colors.Add(Normalize(match.Groups["hex"].Value));
            }

            var basedOn = Regex.Match(block.Attrs, @"BasedOn=""\{StaticResource (?<base>[A-Za-z0-9]+)\}""");
            if (basedOn.Success && !string.Equals(basedOn.Groups["base"].Value, key, StringComparison.Ordinal))
            {
                colors.UnionWith(Resolve(basedOn.Groups["base"].Value, visiting));
            }

            resolved[key] = colors;
            return colors;
        }

        foreach (var key in blocks.Keys)
        {
            Resolve(key);
        }

        return resolved;
    }

    private static string[] ReadPaintedColors(
        string page,
        IReadOnlyDictionary<string, string> tokenColors,
        IReadOnlyDictionary<string, HashSet<string>> themedStyleColors)
    {
        var xaml = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(Path.Combine(AppRelativePath, page)));
        var colors = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (Match match in LightBindingPattern.Matches(xaml))
        {
            colors.Add(Normalize(match.Groups["hex"].Value));
        }

        foreach (Match match in TokenReferencePattern.Matches(xaml))
        {
            if (tokenColors.TryGetValue(match.Groups["key"].Value, out var hex))
            {
                colors.Add(hex);
            }
        }

        foreach (Match match in StyleReferencePattern.Matches(xaml))
        {
            if (themedStyleColors.TryGetValue(match.Groups["key"].Value, out var styleColors))
            {
                colors.UnionWith(styleColors);
            }
        }

        var codeBehind = File.ReadAllText(
            P31VectorReplayTests.FindRepositoryFile(Path.Combine(AppRelativePath, page + ".cs")));
        foreach (Match match in CodeBehindPalettePattern.Matches(codeBehind))
        {
            if (CodeBehindColors.TryGetValue(match.Groups["property"].Value, out var selector))
            {
                colors.Add(Normalize(selector(StoreScreenPalette.Light)));
            }
        }

        return colors.OrderBy(color => color, StringComparer.Ordinal).ToArray();
    }

    private static IReadOnlyCollection<string> ReadBoardColors(string board)
    {
        var html = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(Path.Combine("docs", "design", board)));
        return HexPattern.Matches(html)
            .Select(match => Normalize(match.Groups["hex"].Value))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private static Dictionary<string, string> ReadTokenColors()
    {
        var xaml = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(Path.Combine(AppRelativePath, "Resources", "DesignTokens.xaml")));
        var colors = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (Match match in TokenColorPattern.Matches(xaml))
        {
            colors[match.Groups["key"].Value] = Normalize(match.Groups["hex"].Value);
        }

        return colors;
    }

    private static IEnumerable<(string Id, string Page, string[] Boards)> ReadPlanScreens()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(PlanRelativePath)));
        foreach (var screen in document.RootElement.GetProperty("screens").EnumerateArray())
        {
            yield return (
                screen.GetProperty("id").GetString()!,
                screen.GetProperty("page").GetString()!,
                screen.GetProperty("boards").EnumerateArray().Select(board => board.GetString()!).ToArray());
        }
    }

    /// <summary>Upper-cases a hex and expands the <c>#fff</c> shorthand the boards use.</summary>
    private static string Normalize(string hex)
    {
        var digits = hex.TrimStart('#').ToUpperInvariant();
        if (digits.Length == 3)
        {
            digits = string.Concat(digits.Select(c => c.ToString(CultureInfo.InvariantCulture) + c));
        }

        return "#" + digits;
    }
}
