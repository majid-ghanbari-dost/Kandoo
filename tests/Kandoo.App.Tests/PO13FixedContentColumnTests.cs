using System.Text;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// PO 2026-12-18 (screens 55-57): every rail page shows the same fixed-width centred column.
/// The width is no longer left to the page content (a centred layout shrinks or stretches to its
/// content); <c>ContentColumnFit</c> pins WidthRequest = min(MaximumWidthRequest, content area).
/// Source-pinned: this is not a run-time layout test.
/// </summary>
public sealed class PO13FixedContentColumnTests
{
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

    private static string Read(string file) =>
        File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "Kandoo.App", file), Encoding.UTF8)
            .Replace("\r\n", "\n");

    [Fact]
    public void TheFitHelperPinsTheColumnToMinOfMaximumAndContentArea()
    {
        var helper = Read("ContentColumnFit.cs");

        Assert.Contains("content.MaximumWidthRequest", helper, StringComparison.Ordinal);
        Assert.Contains("double target = Math.Min(maximum, available);", helper, StringComparison.Ordinal);
        Assert.Contains("content.WidthRequest = target;", helper, StringComparison.Ordinal);
        Assert.Contains("scroll.SizeChanged", helper, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryNavigationPathAppliesTheFit()
    {
        var navigation = Read("KandooNavigation.cs");

        Assert.Contains("ContentColumnFit.Apply(contentRoot);", navigation, StringComparison.Ordinal);
        Assert.Contains("ContentColumnFit.Apply(args.Page);", navigation, StringComparison.Ordinal);
    }

    [Fact]
    public void TheRuledMaximumsStayOwnedByTheSidebarHelper()
    {
        var sidebar = Read("StoreSidebarHelper.cs");

        Assert.Contains("public const double FormContentMaxWidth = 960;", sidebar, StringComparison.Ordinal);
        Assert.Contains("public const double ListContentMaxWidth = 1180;", sidebar, StringComparison.Ordinal);
    }
}
