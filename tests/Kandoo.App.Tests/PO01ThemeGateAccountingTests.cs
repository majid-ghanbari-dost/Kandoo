using System.Text.RegularExpressions;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// PO-01 build-failing gate for the Accounting page (PO screen 39): a chip or toggle takes its fill
/// AND its label from one light/dark pair, no FIXED light fill / fixed dark label is built in code,
/// and the rows are rebuilt when the theme changes. Source-pinned like the other App tests.
/// </summary>
public sealed class PO01ThemeGateAccountingTests
{
    private const string Page = "src/Kandoo.App/AccountingPage.xaml.cs";

    private static readonly Regex FixedLightFill = new(
        @"BackgroundColor\s*=\s*(StoreSidebarHelper\.(Wax|Cream|CardWhite)\b|Colors\.White\b)",
        RegexOptions.Compiled);

    private static readonly Regex FixedDarkLabel = new(
        @"TextColor\s*=\s*StoreSidebarHelper\.(Ink|Cream|MutedInk|UnconfirmedBrown)\b",
        RegexOptions.Compiled);

    [Fact]
    public void AccountingPage_NeverPairsAFixedFillOrAFixedLabelWithTheTheme()
    {
        var source = File.ReadAllText(Path.Combine(FindRepoRoot(), Page));
        Assert.DoesNotMatch(FixedLightFill, source);
        Assert.DoesNotMatch(FixedDarkLabel, source);
    }

    [Fact]
    public void AccountingPage_ChipsAndToggleUseOneThemePairForFillAndLabel()
    {
        var source = File.ReadAllText(Path.Combine(FindRepoRoot(), Page));
        Assert.Contains("button.SetAppThemeColor(Button.BackgroundColorProperty, ChipLightFill, ChipDarkFill);", source, StringComparison.Ordinal);
        Assert.Contains("button.SetAppThemeColor(Button.TextColorProperty, ChipLightText, ChipDarkText);", source, StringComparison.Ordinal);
        // The honey (active) state always carries dark ink.
        Assert.Contains("button.SetAppThemeColor(Button.TextColorProperty, ChipLightText, ChipLightText);", source, StringComparison.Ordinal);
        Assert.Contains("StyleToggle(ProViewToggleButton, enabled);", source, StringComparison.Ordinal);
    }

    [Fact]
    public void AccountingPage_RebuildsItsRowsWhenTheThemeChanges()
    {
        var source = File.ReadAllText(Path.Combine(FindRepoRoot(), Page));
        Assert.Contains("app.RequestedThemeChanged += OnThemeChanged;", source, StringComparison.Ordinal);
        Assert.Contains("app.RequestedThemeChanged -= OnThemeChanged;", source, StringComparison.Ordinal);
        Assert.Contains("Dispatcher.Dispatch(RenderData)", source, StringComparison.Ordinal);
    }

    private static string FindRepoRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "Kandoo.sln")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("Could not locate Kandoo.sln from test base directory.");
    }
}
