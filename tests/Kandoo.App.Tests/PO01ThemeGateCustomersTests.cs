using System.Text.RegularExpressions;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// PO-01 build-failing gate for the Customers page: no FIXED light fill / fixed dark label built in
/// code, and the rows are rebuilt when the theme changes. PO-06: the detail card sits under the
/// table unless the window is genuinely wide. Source-pinned like the other App tests.
/// </summary>
public sealed class PO01ThemeGateCustomersTests
{
    private const string Page = "src/Kandoo.App/CustomersPage.xaml.cs";

    private static readonly Regex FixedLightFill = new(
        @"BackgroundColor\s*=\s*(StoreSidebarHelper\.(Wax|Cream|CardWhite)\b|Colors\.White\b)",
        RegexOptions.Compiled);

    private static readonly Regex FixedDarkLabel = new(
        @"TextColor\s*=\s*StoreSidebarHelper\.(Ink|Cream|MutedInk|UnconfirmedBrown)\b",
        RegexOptions.Compiled);

    [Fact]
    public void CustomersPage_NeverPairsAFixedFillOrAFixedLabelWithTheTheme()
    {
        var source = File.ReadAllText(Path.Combine(FindRepoRoot(), Page));
        Assert.DoesNotMatch(FixedLightFill, source);
        Assert.DoesNotMatch(FixedDarkLabel, source);
    }

    [Fact]
    public void CustomersPage_RebuildsItsRowsWhenTheThemeChanges()
    {
        var source = File.ReadAllText(Path.Combine(FindRepoRoot(), Page));
        Assert.Contains("app.RequestedThemeChanged += OnThemeChanged;", source, StringComparison.Ordinal);
        Assert.Contains("app.RequestedThemeChanged -= OnThemeChanged;", source, StringComparison.Ordinal);
        Assert.Contains("Dispatcher.Dispatch(RenderCustomerList)", source, StringComparison.Ordinal);
    }

    [Fact]
    public void CustomersPage_PO06_ResponsiveLayoutUsesMeasuredContentWidthAndDesignMinimums()
    {
        var source = File.ReadAllText(Path.Combine(FindRepoRoot(), Page));
        Assert.Contains("private const double MinimumMasterColumnWidth = 380;", source, StringComparison.Ordinal);
        Assert.Contains("private const double MinimumDetailColumnWidth = 320;", source, StringComparison.Ordinal);
        Assert.Contains("private const double MasterDetailColumnSpacing = 20;", source, StringComparison.Ordinal);
        Assert.Contains("MasterDetailGrid.SizeChanged += OnMasterDetailSizeChanged;", source, StringComparison.Ordinal);
        Assert.Contains("var availableWidth = MasterDetailGrid.Width;", source, StringComparison.Ordinal);
        Assert.Contains("var shouldStack = availableWidth < SideBySideMinWidth;", source, StringComparison.Ordinal);
        Assert.DoesNotContain("if (Width < SideBySideMinWidth)", source, StringComparison.Ordinal);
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
