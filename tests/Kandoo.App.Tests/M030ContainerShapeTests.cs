using System.Text;
using System.Xml.Linq;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// M-030 §4 gate, post-#128 (2026-12-09). The centred container (1180 px lists, 960 px forms and
/// the home page, at least 40 px clear of the rail and of the window edge) is implemented ONCE, in
/// <c>StoreSidebarHelper.ApplyContentContainer</c>, which walks the page at runtime. That helper
/// silently returns when a page does not have the standard <c>[rail | ScrollView]</c> shape, so a
/// page that drifts away from the shape would lose the ruling without any test noticing.
/// This gate therefore pins the shape every rail page must keep — not the width literals, which the
/// helper owns.
/// </summary>
public sealed class M030ContainerShapeTests
{
    private const string MauiNs = "http://schemas.microsoft.com/dotnet/2021/maui";
    private const string XNs = "http://schemas.microsoft.com/winfx/2009/xaml";

    public static IEnumerable<object[]> RailPages() => new[]
    {
        new object[] { "MainPage.xaml" },
        new object[] { "ProductsPage.xaml" },
        new object[] { "ProductEditorPage.xaml" },
        new object[] { "CustomersPage.xaml" },
        new object[] { "InvoicesListPage.xaml" },
        new object[] { "ReturnsPage.xaml" },
        new object[] { "ReceivablesPage.xaml" },
        new object[] { "DevicesPage.xaml" },
        new object[] { "StatesPage.xaml" },
        new object[] { "AccountingPage.xaml" },
        new object[] { "SettingsPage.xaml" }
    };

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

    private static string AppDir => Path.Combine(FindRepoRoot(), "src", "Kandoo.App");

    [Theory]
    [MemberData(nameof(RailPages))]
    public void RailPage_KeepsTheShapeTheCentralContainerRequires(string file)
    {
        XNamespace maui = MauiNs;
        XNamespace x = XNs;
        var document = XDocument.Load(Path.Combine(AppDir, file), LoadOptions.None);
        Assert.NotNull(document.Root);

        // ApplyContentContainer only proceeds when the rail host's Parent is this Grid.
        var root = document.Root!.Elements(maui + "Grid")
            .FirstOrDefault(g => ((string?)g.Attribute("ColumnDefinitions"))?.Replace(" ", string.Empty) == "Auto,*");
        Assert.True(root is not null, $"{file}: root must stay <Grid ColumnDefinitions=\"Auto,*\"> (rail column + content column).");

        var rail = root!.Elements(maui + "VerticalStackLayout")
            .FirstOrDefault(e => (string?)e.Attribute(x + "Name") == "SidebarHost");
        Assert.True(rail is not null, $"{file}: the rail host must stay x:Name=\"SidebarHost\".");
        string railColumn = (string?)rail!.Attribute("Grid.Column") ?? "0";
        Assert.Equal("0", railColumn);

        // The content column is the one the helper centres: a ScrollView in column 1.
        var scroll = root.Elements(maui + "ScrollView")
            .FirstOrDefault(s => ((string?)s.Attribute("Grid.Column")) == "1");
        Assert.True(scroll is not null, $"{file}: content must stay in a <ScrollView Grid.Column=\"1\">.");

        var contentRoot = scroll!.Elements().FirstOrDefault();
        Assert.True(contentRoot is not null, $"{file}: the ScrollView must keep a single content layout.");

        // The 40 px horizontal floor of the ruling: the helper raises anything lower, but the
        // shipped padding is what the boards were measured against, so pin it here.
        string padding = (string?)contentRoot!.Attribute("Padding") ?? string.Empty;
        Assert.False(string.IsNullOrWhiteSpace(padding), $"{file}: the content layout must declare its Padding.");
        var parts = padding.Split(',', StringSplitOptions.TrimEntries);
        double left = double.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture);
        double right = parts.Length >= 3
            ? double.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture)
            : left;
        Assert.True(left >= 40 && right >= 40, $"{file}: horizontal padding {padding} is under the 40 px floor.");

        // The centring itself belongs to the helper; the page body keeps filling its column so a
        // second, competing implementation cannot reappear in XAML.
        string? horizontal = (string?)contentRoot.Attribute("HorizontalOptions");
        Assert.NotEqual("Center", horizontal);
    }

    [Fact]
    public void CentralHelper_KeepsTheRuledWidthsAndIsStillCalledFromAttachSidebar()
    {
        var helper = File.ReadAllText(Path.Combine(AppDir, "StoreSidebarHelper.cs"), Encoding.UTF8).Replace("\r\n", "\n");

        Assert.Contains("public const double FormContentMaxWidth = 960;", helper, StringComparison.Ordinal);
        Assert.Contains("public const double ListContentMaxWidth = 1180;", helper, StringComparison.Ordinal);
        Assert.Contains("ApplyContentContainer(sidebarContainer,", helper, StringComparison.Ordinal);
        Assert.Contains(
            "activeSection == StoreSidebarSection.Home || formLayout ? FormContentMaxWidth : ListContentMaxWidth",
            helper,
            StringComparison.Ordinal);

        // One implementation of one ruling: the helper is the only place that centres the column.
        Assert.Contains("content.HorizontalOptions = LayoutOptions.Center;", helper, StringComparison.Ordinal);
    }
}
