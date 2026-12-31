using System.Text.RegularExpressions;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// PO-01 build-failing gate for the Devices page: a control built in code must never pair a FIXED
/// light fill (or a fixed dark label) with a theme-following counterpart, and views built in code
/// must be rebuilt when the theme changes. Source-pinned like the other App tests; no UI host.
/// </summary>
public sealed class PO01ThemeGateDevicesTests
{
    private const string Page = "src/Kandoo.App/DevicesPage.xaml.cs";

    private static readonly Regex FixedLightFill = new(
        @"BackgroundColor\s*=\s*(StoreSidebarHelper\.(Wax|Cream|CardWhite)\b|Colors\.White\b)",
        RegexOptions.Compiled);

    private static readonly Regex FixedDarkLabel = new(
        @"TextColor\s*=\s*StoreSidebarHelper\.(Ink|Cream|MutedInk|UnconfirmedBrown)\b",
        RegexOptions.Compiled);

    [Fact]
    public void DevicesPage_NeverPairsAFixedFillOrAFixedLabelWithTheTheme()
    {
        var source = File.ReadAllText(Path.Combine(FindRepoRoot(), Page));
        Assert.DoesNotMatch(FixedLightFill, source);
        Assert.DoesNotMatch(FixedDarkLabel, source);
    }

    [Fact]
    public void DevicesPage_RebuildsItsRowsWhenTheThemeChanges()
    {
        var source = File.ReadAllText(Path.Combine(FindRepoRoot(), Page));
        Assert.Contains("app.RequestedThemeChanged += OnThemeChanged;", source, StringComparison.Ordinal);
        Assert.Contains("app.RequestedThemeChanged -= OnThemeChanged;", source, StringComparison.Ordinal);
        Assert.Contains("Dispatcher.Dispatch(() =>", source, StringComparison.Ordinal);
        Assert.Contains("RenderDeviceRows();", source, StringComparison.Ordinal);
        Assert.Contains("RenderDeviceHistory();", source, StringComparison.Ordinal);
    }

    [Fact]
    public void DevicesPage_ShowsNoTechnicalHubWordToTheStore()
    {
        var source = File.ReadAllText(Path.Combine(FindRepoRoot(), Page));
        Assert.Contains("کامپیوتر اصلی فروشگاه", source, StringComparison.Ordinal);
        Assert.DoesNotContain("پلتفرم: {device.Platform}", source, StringComparison.Ordinal);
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
