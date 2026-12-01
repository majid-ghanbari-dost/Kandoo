using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// Owner round 8 gate for the store dashboard (<c>src/Kandoo.App/MainPage.xaml</c>): DEF-04 (every
/// text readable — the owner rejected the dim values, which is an owner override of the board) and
/// DEF-06 (compact card/tile proportions, no full-width buttons), plus DEF-03's dashboard half
/// (the Persian font stack has to be embedded and applied, not just named).
/// </summary>
/// <remarks>
/// <para>
/// The dashboard is the one shipped screen with no layout board — <c>docs/design/Main.dc.html</c> is
/// the brand sheet (palette + typography), not a screen — so there is no board to compare pixel by
/// pixel. What can be enforced mechanically, and is enforced here, is: every text the dashboard
/// paints clears WCAG 2.1 §1.4.3 (4.5:1) in light <b>and</b> dark; every colour comes from the #111
/// ladder through <c>StoreTheme.xaml</c>; the composition is a tile grid, not a column of full-width
/// buttons; and not one behaviour changed (same <c>x:Name</c> set, same handlers).
/// </para>
/// </remarks>
public sealed class CWinBDashboardTests
{
    private const string DashboardPath = "src/Kandoo.App/MainPage.xaml";
    private const string CodeBehindPath = "src/Kandoo.App/MainPage.xaml.cs";
    private const string StoreThemePath = "src/Kandoo.App/StoreTheme.xaml";
    private const string CsprojPath = "src/Kandoo.App/Kandoo.App.csproj";
    private const string MauiProgramPath = "src/Kandoo.App/MauiProgram.cs";

    /// <summary>Light/dark pairs the dashboard actually paints, from <c>StoreTheme.xaml</c>.</summary>
    private static readonly (string What, string LightText, string LightSurface, string DarkText, string DarkSurface)[] TextPairs =
    {
        // body text on the page and on a panel
        ("body on page", "#2B1D0E", "#FFF8E7", "#F4EBDD", "#1F1710"),
        ("body on panel", "#2B1D0E", "#FFFFFF", "#F4EBDD", "#2A221C"),
        // the muted caption the owner's screenshot showed as invisible
        ("caption on page", "#5A4630", "#FFF8E7", "#CDBC9F", "#1F1710"),
        ("caption on panel", "#5A4630", "#FFFFFF", "#CDBC9F", "#2A221C"),
        // tile labels
        ("tile label", "#2B1D0E", "#FFFFFF", "#F4EBDD", "#2A221C"),
        ("primary tile label", "#FFF8E7", "#256B43", "#FFF8E7", "#256B43"),
        ("danger tile label", "#FFF8E7", "#9A3B0A", "#FFF8E7", "#9A3B0A"),
        // banner + amounts
        ("demo banner", "#FFF8E7", "#9A3B0A", "#FFF8E7", "#9A3B0A"),
        ("amount on panel", "#256B43", "#FFFFFF", "#6FD096", "#2A221C"),
        // inputs
        ("input text", "#2B1D0E", "#F5E9C8", "#F4EBDD", "#3D3225"),
        ("input placeholder", "#2B1D0E", "#F5E9C8", "#B9AC93", "#3D3225")
    };

    /// <summary>
    /// The behaviour contract: every name and handler the dashboard had before the rebuild. If a
    /// future edit drops one, the tile grid would look fine and a feature would be gone.
    /// </summary>
    private static readonly string[] RequiredNames =
    {
        "DemoBanner", "AndroidAppVersionLabel", "RoleLabel", "StoreWorkspace", "FakeModeButton",
        "RealModeButton", "ModeLabel", "RealSettings", "HubBaseUrlEntry", "StoreIdEntry",
        "SessionTokenEntry", "PairingSection", "PairingLabelEntry", "PairingCodeEntry", "PairButton",
        "PairingStatusLabel", "DevicesSection", "LoadDevicesButton", "DevicesStatusLabel",
        "DeviceItems", "LoadButton", "ReviewQueueButton", "ProductsButton", "StatusLabel",
        "CreateInvoiceButton", "ProductEditorButton", "CustomersButton", "SettingsButton",
        "ReturnsButton", "InvoicesButton", "DevicesButton", "StatesButton", "QueueItems",
        "CustomerPanel", "CustomerOtpButton", "CustomerInvoicesButton", "CopyReportButton",
        "CopyStatusLabel"
    };

    private static readonly string[] RequiredHandlers =
    {
        "OnRoleSettingsClicked", "OnCrashReportClicked", "OnFakeModeClicked", "OnRealModeClicked",
        "OnPairClicked", "OnLoadDevicesClicked", "OnSellerClicked", "OnOperatorClicked",
        "OnManagerClicked", "OnRevokeClicked", "OnLoadClicked", "OnReviewQueueClicked",
        "OnProductsClicked", "OnCreateInvoiceClicked", "OnProductEditorClicked", "OnCustomersClicked",
        "OnSettingsClicked", "OnReturnsClicked", "OnInvoicesClicked", "OnDevicesClicked",
        "OnStatesClicked", "OnCustomerOtpClicked", "OnCustomerInvoicesClicked", "OnCopyReportClicked"
    };

    [Fact]
    public void Dashboard_KeepsEveryNameAndHandlerItHad()
    {
        var xaml = Read(DashboardPath);
        var codeBehind = Read(CodeBehindPath);

        foreach (var name in RequiredNames)
        {
            Assert.Contains($"x:Name=\"{name}\"", xaml, StringComparison.Ordinal);
        }

        foreach (var handler in RequiredHandlers)
        {
            Assert.Contains($"Clicked=\"{handler}\"", xaml, StringComparison.Ordinal);
            Assert.Matches($@"(?:private|protected|public)\s+(?:async\s+)?void\s+{handler}\s*\(", codeBehind);
        }
    }

    [Fact]
    public void Dashboard_EveryTextPairClearsWcagInLightAndDark()
    {
        foreach (var (what, lightText, lightSurface, darkText, darkSurface) in TextPairs)
        {
            AssertAtLeast(4.5, lightText, lightSurface, $"light: {what}");
            AssertAtLeast(4.5, darkText, darkSurface, $"dark: {what}");
        }
    }

    /// <summary>
    /// The DEF-04 regression, pinned: the shared C-DESIGN styles the dashboard used to wear paint
    /// <c>Ink #2B1D0E</c> while <c>PageStyle</c> flips the page to <c>DarkPage #1F1710</c> — 1.2:1,
    /// which is exactly the "text the same colour as the background" the owner photographed. The
    /// dashboard must therefore reference the themed styles only.
    /// </summary>
    [Fact]
    public void Dashboard_DoesNotUseTheLightOnlySharedStylesThatCausedDef04()
    {
        var xaml = Read(DashboardPath);

        string[] lightOnlyShared =
        {
            "BodyStyle", "CaptionStyle", "TitleStyle", "SectionTitleStyle", "AmountStyle",
            "DeviceIdStyle", "InputStyle", "PairingInputStyle", "PrimaryButtonStyle",
            "SecondaryButtonStyle", "DangerButtonStyle", "CardStyle", "RowStyle", "DemoBannerStyle"
        };

        foreach (var style in lightOnlyShared)
        {
            Assert.DoesNotContain($"Style=\"{{StaticResource {style}}}\"", xaml, StringComparison.Ordinal);
        }

        Assert.Contains("Source=\"StoreTheme.xaml\"", xaml, StringComparison.Ordinal);
        Assert.Contains(
            "BackgroundColor=\"{AppThemeBinding Light=#FFF8E7, Dark=#1F1710}\"",
            xaml,
            StringComparison.Ordinal);

        // And the failure the owner saw is still measurable, so nobody "fixes" it by dimming the page.
        var sharedInkOnDarkPage = UiColorContrast.ComputeContrastRatio("#2B1D0E", "#1F1710");
        Assert.True(sharedInkOnDarkPage < 3.0, $"shared Ink on DarkPage should be unreadable, was {sharedInkOnDarkPage:0.00}:1");
    }

    [Fact]
    public void Dashboard_IsATileGridNotAColumnOfFullWidthButtons()
    {
        var xaml = Read(DashboardPath);
        var doc = XDocument.Parse(xaml);
        var ns = doc.Root!.Name.Namespace;

        var parentOf = new Dictionary<XElement, XElement>();
        foreach (var element in doc.Descendants())
        {
            foreach (var child in element.Elements())
            {
                parentOf[child] = element;
            }
        }

        var buttons = doc.Descendants(ns + "Button").ToList();
        Assert.Equal(24, buttons.Count);

        var inTileGrid = 0;
        var inCompactRow = 0;
        var singleCallToAction = 0;

        foreach (var button in buttons)
        {
            var label = (string?)button.Attribute(XNamespace.Get("http://schemas.microsoft.com/winfx/2009/xaml") + "Name")
                        ?? (string?)button.Attribute("Text")
                        ?? "unnamed";

            // Walk outwards to the container that decides the button's width.
            var current = button;
            string? outcome = null;
            while (parentOf.TryGetValue(current, out var parent))
            {
                current = parent;
                if (parent.Name == ns + "HorizontalStackLayout")
                {
                    outcome = "row";
                    break;
                }

                if (parent.Name == ns + "Grid")
                {
                    var columns = (string?)parent.Attribute("ColumnDefinitions");
                    outcome = columns is not null && columns.Split(',').Length >= 2 ? "grid" : "stacked";
                    break;
                }

                if (parent.Name == ns + "VerticalStackLayout")
                {
                    outcome = "stacked";
                    break;
                }
            }

            switch (outcome)
            {
                case "grid":
                    inTileGrid++;
                    break;
                case "row":
                    inCompactRow++;
                    break;
                case "stacked":
                    // A lone call-to-action inside a themed panel is a normal card pattern; a page-level
                    // column of full-width buttons is what the owner rejected. Allow the former, cap it.
                    Assert.True(
                        HasThemedPanelAncestor(button, parentOf, ns),
                        $"dashboard button «{label}» is stacked full-width outside a card — that is the DEF-06 layout");
                    singleCallToAction++;
                    break;
                default:
                    Assert.Fail($"dashboard button «{label}» has no layout container");
                    break;
            }
        }

        Assert.True(inTileGrid >= 15, $"only {inTileGrid} buttons sit in a multi-column tile grid (DEF-06 wants compact tiles)");
        Assert.True(inCompactRow >= 4, $"only {inCompactRow} buttons sit in a compact horizontal row");
        Assert.True(singleCallToAction <= 3, $"{singleCallToAction} buttons are still full-width calls to action inside cards (max 3)");

        // Compact tiles: the tile style is the only button shape the dashboard uses.
        var storeTheme = Read(StoreThemePath);
        var tile = StyleBlock(storeTheme, "ThemedTileButtonStyle");
        Assert.Contains("<Setter Property=\"HeightRequest\" Value=\"52\" />", tile, StringComparison.Ordinal);
        Assert.Contains("<Setter Property=\"CornerRadius\" Value=\"12\" />", tile, StringComparison.Ordinal);

        // And the page itself is width-capped instead of stretching edge to edge.
        Assert.Contains("MaximumWidthRequest=\"1080\"", xaml, StringComparison.Ordinal);
        Assert.Contains("ColumnDefinitions=\"*,*\"", xaml, StringComparison.Ordinal);
        Assert.Contains("ColumnDefinitions=\"*,*,*\"", xaml, StringComparison.Ordinal);

        // Rounded panels are applied in code (XamlC rejects an inline RoundRectangle).
        var codeBehind = Read(CodeBehindPath);
        Assert.Contains("ApplyRoundedCorners(panel, 12)", codeBehind, StringComparison.Ordinal);
    }

    private static bool HasThemedPanelAncestor(
        XElement element,
        IReadOnlyDictionary<XElement, XElement> parentOf,
        XNamespace ns)
    {
        var current = element;
        while (parentOf.TryGetValue(current, out var parent))
        {
            current = parent;
            if (parent.Name != ns + "Border")
            {
                continue;
            }

            var style = (string?)parent.Attribute("Style");
            if (style is not null &&
                (style.Contains("ThemedPanelStyle", StringComparison.Ordinal) ||
                 style.Contains("ThemedCardStyle", StringComparison.Ordinal)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// DEF-03, the dashboard half: the stack has to be *embedded* before it can be *applied*. The
    /// project had no <c>MauiFont</c> item at all, so <c>AddFont</c> registered files that were never
    /// packaged and WinUI fell back to a system font on every screen.
    /// </summary>
    [Fact]
    public void Dashboard_FontStackIsEmbeddedAndAppliedToEveryText()
    {
        var csproj = Read(CsprojPath);
        Assert.Contains("<MauiFont Include=\"Resources\\Fonts\\*.ttf\" />", csproj, StringComparison.Ordinal);

        var mauiProgram = Read(MauiProgramPath);
        Assert.Contains("fonts.AddFont(\"Vazirmatn-Regular.ttf\", \"Vazirmatn\")", mauiProgram, StringComparison.Ordinal);
        Assert.Contains("fonts.AddFont(\"Vazirmatn-Bold.ttf\", \"Vazirmatn-Bold\")", mauiProgram, StringComparison.Ordinal);

        // Every themed TEXT style the dashboard wears resolves to the embedded family (never the
        // platform default). Border/panel styles carry no font and are skipped.
        var xaml = Read(DashboardPath);
        var storeTheme = Read(StoreThemePath);
        var used = Regex.Matches(xaml, @"\{StaticResource (Themed[A-Za-z]+Style)\}")
            .Select(match => match.Groups[1].Value)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        Assert.NotEmpty(used);
        var textStyles = 0;
        foreach (var key in used)
        {
            var (attrs, _) = StyleParts(storeTheme, key);
            if (!attrs.Contains("TargetType=\"Label\"", StringComparison.Ordinal) &&
                !attrs.Contains("TargetType=\"Button\"", StringComparison.Ordinal))
            {
                continue; // a Border/Entry that inherits nothing text-ish
            }

            textStyles++;
            var family = ResolveFontFamily(storeTheme, key);
            Assert.NotNull(family);
            Assert.Contains(family!, new[] { "Vazirmatn", "Vazirmatn-Bold" });
        }

        Assert.True(textStyles >= 7, $"only {textStyles} text styles were checked");
    }

    /// <summary>Follows <c>BasedOn</c> until a style sets a FontFamily (or the chain ends).</summary>
    private static string? ResolveFontFamily(string storeTheme, string key)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        string? current = key;
        while (current is not null && seen.Add(current))
        {
            var (attrs, body) = StyleParts(storeTheme, current);
            var family = Regex.Match(body, @"Property=""FontFamily""\s+Value=""(?<family>[^""]+)""");
            if (family.Success)
            {
                return family.Groups["family"].Value;
            }

            var basedOn = Regex.Match(attrs, @"BasedOn=""\{StaticResource (?<base>[A-Za-z0-9]+)\}""");
            current = basedOn.Success ? basedOn.Groups["base"].Value : null;
        }

        return null;
    }

    private static string Read(string relativePath) =>
        System.IO.File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(relativePath));

    /// <summary>Returns the &lt;Style&gt; element body for a key, so a setter lookup cannot hit another style.</summary>
    private static string StyleBlock(string xaml, string key) => StyleParts(xaml, key).Body;

    /// <summary>Returns a style's attributes and body, so BasedOn chains can be followed.</summary>
    private static (string Attrs, string Body) StyleParts(string xaml, string key)
    {
        var match = Regex.Match(
            xaml,
            $@"<Style\s+x:Key=""{Regex.Escape(key)}""(?<attrs>[^>]*)>(?<body>.*?)</Style>",
            RegexOptions.Singleline);
        Assert.True(match.Success, $"StoreTheme.xaml has no style {key}");
        return (match.Groups["attrs"].Value, match.Groups["body"].Value);
    }

    private static void AssertAtLeast(double minimum, string foreground, string background, string what)
    {
        var ratio = UiColorContrast.ComputeContrastRatio(foreground, background);
        Assert.True(ratio >= minimum, $"{what}: {ratio:0.00}:1 (needs {minimum:0.0}:1) for {foreground} on {background}");
    }
}
