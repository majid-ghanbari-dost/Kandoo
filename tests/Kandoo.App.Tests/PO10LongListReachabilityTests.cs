using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// PO-10: a long list must be reachable to its LAST choice. The control lists every matching choice
/// (no row cap) inside a fixed-height ScrollView, so a list longer than the visible window scrolls.
/// Source-pinned (there is no UI host in this test project); the filter itself returns all 250 of
/// 250 choices in <c>DropdownFilterTests</c>.
/// </summary>
public sealed class PO10LongListReachabilityTests
{
    private static string Source() =>
        File.ReadAllText(Path.Combine(FindRepoRoot(), "src/Kandoo.App/SearchableDropdown.cs"));

    [Fact]
    public void TheListHasNoRowCap()
    {
        var source = Source();
        Assert.DoesNotContain("MaxRows", source, StringComparison.Ordinal);
        Assert.Contains("foreach (var match in matches)", source, StringComparison.Ordinal);
        Assert.Contains("_listScroll.HeightRequest = Math.Min(MaxListHeight, matches.Count * RowHeight);", source, StringComparison.Ordinal);
    }

    [Fact]
    public void TheListIsAFixedHeightScrollViewSoALongListScrollsToItsLastChoice()
    {
        var source = Source();
        Assert.Contains("_listScroll = new ScrollView { Content = _listStack };", source, StringComparison.Ordinal);
        Assert.Contains("private const double MaxListHeight = 200;", source, StringComparison.Ordinal);
        Assert.Contains("private const double RowHeight = 40;", source, StringComparison.Ordinal);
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
