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
}
