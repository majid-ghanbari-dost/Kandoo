using Xunit;

namespace Kandoo.App.Tests;

/// <summary>PO-07: group/subgroup creation popovers must anchor to the field that opened them.</summary>
public sealed class PO07GroupPopoverPlacementTests
{
    private static string Read(string path) =>
        File.ReadAllText(Path.Combine(FindRepoRoot(), path));

    [Fact]
    public void CreateAndEditPopoversUseFieldAlignedHostGrids()
    {
        var xaml = Read("src/Kandoo.App/ProductEditorPage.xaml");
        var code = Read("src/Kandoo.App/ProductEditorPage.xaml.cs");

        Assert.Contains("x:Name=\"CreateGroupPopoverHost\"", xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"EditGroupPopoverHost\"", xaml, StringComparison.Ordinal);
        Assert.Contains("ColumnDefinitions=\"130,*,Auto,*,Auto\"", xaml, StringComparison.Ordinal);
        Assert.Contains("ColumnDefinitions=\"190,*,Auto,*,Auto\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Grid.SetColumn(popover, isSubgroup ? 3 : 1);", code, StringComparison.Ordinal);
        Assert.Contains("Grid.SetColumnSpan(popover, 2);", code, StringComparison.Ordinal);
        Assert.DoesNotContain("Margin=\"0,0,140,0\"", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("Margin=\"0,0,200,0\"", xaml, StringComparison.Ordinal);
    }

    private static string FindRepoRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "Kandoo.sln")))
                return current.FullName;
            current = current.Parent;
        }

        throw new InvalidOperationException("Could not locate Kandoo.sln from test base directory.");
    }
}
