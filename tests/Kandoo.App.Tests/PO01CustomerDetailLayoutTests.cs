using Xunit;

namespace Kandoo.App.Tests;

public sealed class PO01CustomerDetailLayoutTests
{
    [Fact]
    public void CustomerDetailPanelKeepsEnoughWidthForItsFieldsAtMinimumWindowSize()
    {
        var xaml = File.ReadAllText(
            P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/CustomersPage.xaml"));

        Assert.Contains("ColumnDefinitions=\"*,320\"", xaml, StringComparison.Ordinal);
        Assert.Contains("MinimumWidthRequest=\"320\"", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void CustomerDetailLayoutUsesMeasuredContentWidthAndDesignMinimums()
    {
        var source = File.ReadAllText(
            P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/CustomersPage.xaml.cs"));

        Assert.Contains("private const double MinimumMasterColumnWidth = 380;", source, StringComparison.Ordinal);
        Assert.Contains("private const double MinimumDetailColumnWidth = 320;", source, StringComparison.Ordinal);
        Assert.Contains("private const double MasterDetailColumnSpacing = 20;", source, StringComparison.Ordinal);
        Assert.Contains("MasterDetailGrid.SizeChanged += OnMasterDetailSizeChanged;", source, StringComparison.Ordinal);
        Assert.Contains("var availableWidth = MasterDetailGrid.Width;", source, StringComparison.Ordinal);
        Assert.Contains("var shouldStack = availableWidth < SideBySideMinWidth;", source, StringComparison.Ordinal);
        Assert.DoesNotContain("SizeChanged += OnPageSizeChanged;", source, StringComparison.Ordinal);
        Assert.DoesNotContain("if (Width < SideBySideMinWidth)", source, StringComparison.Ordinal);
    }
}
