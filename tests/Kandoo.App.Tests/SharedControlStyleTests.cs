using Xunit;

using System.Text.RegularExpressions;

namespace Kandoo.App.Tests;

/// <summary>
/// PO 2026-12-01 §3 — shared control styles: the single DesignTokens dictionary carries the
/// complete, board-aligned control system for BOTH themes and no page re-declares one of the
/// shared keys locally. Token colors themselves are contrast-tested by
/// DesignTokenThemeContrastTests; this file pins the STRUCTURE (keys, target types, theme
/// bindings, implicit styles) and the absence of local shadow copies.
/// </summary>
public sealed class SharedControlStyleTests
{
    private const string TokensPath = "src/Kandoo.App/Resources/DesignTokens.xaml";
    private const string AppRoot = "src/Kandoo.App";

    private static string Tokens() => File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(TokensPath));

    private static string AppFile(string relative) =>
        File.ReadAllText(P31VectorReplayTests.FindRepositoryFile($"{AppRoot}/{relative}"));

    [Fact]
    public void SharedControlKeys_Exist_WithExpectedTargetTypes()
    {
        var raw = Tokens();
        var expected = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["PageStyle"] = "ContentPage",
            ["BodyStyle"] = "Label",
            ["FieldLabelStyle"] = "Label",
            ["FieldHelperStyle"] = "Label",
            ["FieldErrorStyle"] = "Label",
            ["NavLabelStyle"] = "Label",
            ["NavLabelActiveStyle"] = "Label",
            ["InputStyle"] = "Entry",
            ["PairingInputStyle"] = "Editor",
            ["BoardInputStyle"] = "Entry",
            ["FieldBorderStyle"] = "Border",
            ["FieldEntryStyle"] = "Entry",
            ["FieldPickerStyle"] = "Picker",
            ["PrimaryButtonStyle"] = "Button",
            ["SecondaryButtonStyle"] = "Button",
            ["OutlinedButtonStyle"] = "Button",
            ["DangerButtonStyle"] = "Button",
            ["RowStyle"] = "Border",
            ["CardStyle"] = "Border",
            ["ListRowStyle"] = "Border",
            ["BoardCardStyle"] = "Border",
            ["WhiteCardStyle"] = "Border",
            ["ChipBorderStyle"] = "Border",
            ["ChipBorderPendingStyle"] = "Border",
            ["ChipBorderSentStyle"] = "Border",
            ["ChipBorderNeutralStyle"] = "Border",
            ["ChipLabelStyle"] = "Label",
            ["ChipLabelNeutralStyle"] = "Label",
            ["StepCircleStyle"] = "Border",
            ["StepCircleActiveStyle"] = "Border",
            ["StepCircleDoneStyle"] = "Border",
            ["StepNumberStyle"] = "Label",
            ["StepCaptionStyle"] = "Label",
            ["DialogScrimStyle"] = "Grid",
            ["DialogCardStyle"] = "Border",
            ["DialogTitleStyle"] = "Label",
            ["DialogBodyStyle"] = "Label",
            ["ToastBorderStyle"] = "Border",
            ["ToastLabelStyle"] = "Label",
            ["CheckBoxStyle"] = "CheckBox",
        };

        foreach (var (key, target) in expected)
        {
            var match = Regex.Match(raw,
                "<Style\\s+x:Key=\"" + Regex.Escape(key) + "\"\\s+TargetType=\"" + target + "\"",
                RegexOptions.CultureInvariant);
            Assert.True(match.Success, $"DesignTokens.xaml must define {key} (TargetType={target}).");
            var declared = Regex.Matches(raw, "x:Key=\"" + Regex.Escape(key) + "\"", RegexOptions.CultureInvariant).Count;
            Assert.True(declared == 1, $"{key} is declared {declared} times in DesignTokens.xaml.");
        }
    }

    [Fact]
    public void PrimaryButton_IsTheBoardHoneyCta_NotTheOldGreen()
    {
        var raw = Tokens();
        var primary = Regex.Match(raw, "<Style x:Key=\"PrimaryButtonStyle\".*?</Style>", RegexOptions.Singleline).Value;
        Assert.Contains("{StaticResource Honey}", primary);
        Assert.Contains("{StaticResource Ink}", primary);
        Assert.Contains("CornerRadius", primary);
        Assert.DoesNotContain("Green", primary);

        var secondary = Regex.Match(raw, "<Style x:Key=\"SecondaryButtonStyle\".*?</Style>", RegexOptions.Singleline).Value;
        Assert.Contains("BasedOn=\"{StaticResource PrimaryButtonStyle}\"", secondary);
        Assert.Contains("{AppThemeBinding Light={StaticResource Wax}, Dark={StaticResource DarkWax}}", secondary);

        var danger = Regex.Match(raw, "<Style x:Key=\"DangerButtonStyle\".*?</Style>", RegexOptions.Singleline).Value;
        Assert.Contains("{StaticResource Review}", danger);
        Assert.Contains("{StaticResource Cream}", danger);
    }

    [Fact]
    public void ThemeVaryingStyles_BindBothThemes_AndNothingShipsUnbound()
    {
        var raw = Tokens();
        // Every style whose setters reference a surface color must theme-bind the surface.
        foreach (var key in new[]
        {
            "InputStyle", "PairingInputStyle", "BoardInputStyle", "FieldBorderStyle", "FieldEntryStyle",
            "PageStyle", "RowStyle", "CardStyle", "BoardCardStyle", "WhiteCardStyle",
            "ChipBorderNeutralStyle", "StepCircleStyle", "ToastBorderStyle", "DialogScrimStyle", "DialogCardStyle",
        })
        {
            var block = Regex.Match(raw, "<Style x:Key=\"" + Regex.Escape(key) + "\".*?</Style>", RegexOptions.Singleline).Value;
            Assert.False(string.IsNullOrEmpty(block), $"missing {key}");
            Assert.Contains("AppThemeBinding", block);
        }
    }

    [Fact]
    public void ListRowStyle_InheritsThemeBoundRowStyle_AndAddsNoUnboundSurface()
    {
        // ListRowStyle carries no color setters of its own (it is BasedOn the theme-bound
        // RowStyle and only adds padding), so it must stay that way: if a raw surface setter
        // ever appears here without a theme binding, dark mode forks.
        var raw = Tokens();
        var block = Regex.Match(raw, "<Style x:Key=\"ListRowStyle\".*?</Style>", RegexOptions.Singleline).Value;
        Assert.False(string.IsNullOrEmpty(block), "missing ListRowStyle");
        Assert.Contains("BasedOn=\"{StaticResource RowStyle}\"", block);
        Assert.DoesNotContain("BackgroundColor", block);
        Assert.DoesNotContain("Stroke\"", block);
    }

    [Fact]
    public void ImplicitStyles_CoverEveryInteractiveControlType()
    {
        // Without an implicit style a platform default leaks onto a screen (the PO's §3 goal:
        // no default platform control look anywhere). Button/Label/Entry/Editor/CheckBox are
        // the interactive set Kandoo uses; explicit Style= always wins over these.
        var raw = Tokens();
        foreach (var target in new[] { "Button", "Label", "Entry", "Editor", "CheckBox" })
        {
            Assert.Matches(
                new Regex("<Style\\s+TargetType=\"" + target + "\"\\s+BasedOn=\"", RegexOptions.CultureInvariant),
                raw);
        }
    }

    [Fact]
    public void NoPageRedeclaresASharedKeyLocally()
    {
        // A page-local <Style x:Key="…"> that duplicates a shared key silently shadows the
        // shared style for that page (local wins) and forks the design system.
        var sharedKeys = Regex.Matches(Tokens(), "x:Key=\"([A-Za-z0-9_]+)\"")
            .Select(m => m.Groups[1].Value)
            .ToHashSet(StringComparer.Ordinal);

        var projectDir = Path.GetDirectoryName(P31VectorReplayTests.FindRepositoryFile(AppRoot + "/Kandoo.App.csproj"))!;
        var repoRoot = Path.GetFullPath(Path.Combine(projectDir, "..", ".."));
        foreach (var xaml in Directory.EnumerateFiles(Path.Combine(repoRoot, AppRoot), "*.xaml", SearchOption.AllDirectories))
        {
            if (Path.GetFileName(xaml) == "DesignTokens.xaml") continue;
            var raw = File.ReadAllText(xaml);
            foreach (Match m in Regex.Matches(raw, "<Style\\s+x:Key=\"([A-Za-z0-9_]+)\""))
            {
                Assert.False(sharedKeys.Contains(m.Groups[1].Value),
                    $"{Path.GetFileName(xaml)} re-declares shared key '{m.Groups[1].Value}'; use the shared style instead of a local copy.");
            }
        }
    }

    [Fact]
    public void DialogAndToastPages_UseTheSharedStyles_AndStayRtl()
    {
        var dialog = AppFile("KandooDialogPage.xaml");
        Assert.Contains("{StaticResource DialogCardStyle}", dialog);
        Assert.Contains("{StaticResource DialogTitleStyle}", dialog);
        Assert.Contains("{StaticResource DialogBodyStyle}", dialog);
        Assert.Contains("FlowDirection=\"RightToLeft\"", dialog);
        Assert.Contains("{StaticResource PrimaryButtonStyle}", dialog);

        var toast = AppFile("KandooToastPage.xaml");
        Assert.Contains("{StaticResource ToastBorderStyle}", toast);
        Assert.Contains("{StaticResource ToastLabelStyle}", toast);
        Assert.Contains("FlowDirection=\"RightToLeft\"", toast);
    }

    [Fact]
    public void LegacyGreenPrimaryAndWaxSecondaryDoNotRegress()
    {
        // Historical semantics were inverted (green primary/honey secondary). Guard the board
        // order: honey primary, wax secondary, review danger — anything else is a regression.
        var raw = Tokens();
        var legacy = Regex.Match(raw, "<Style x:Key=\"PrimaryButtonStyle\".*?</Style>", RegexOptions.Singleline).Value;
        Assert.DoesNotContain("{StaticResource Green}", legacy);

        var legacySecondary = Regex.Match(raw, "<Style x:Key=\"SecondaryButtonStyle\".*?</Style>", RegexOptions.Singleline).Value;
        Assert.DoesNotContain("{StaticResource Honey}", legacySecondary);
    }
}
