using System.Xml.Linq;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// M-030 §4 gate — page content sits in a CENTRED container: 1180 px for lists and tables, 960 px
/// for forms and the home page, at least 40 px clear of the rail and of the window edge. Before
/// this, the containers were <c>HorizontalOptions="Fill"</c> with no shared width rule, so the
/// content hugged the rail and left the other half of the window empty (the PO's screenshot 32).
/// Widths and padding are read from the shipped XAML, not restated by hand.
/// </summary>
public sealed class M030LayoutContainerTests
{
    public static IEnumerable<object[]> ListPages() => new[]
    {
        new object[] { "ProductsPage.xaml" },
        new object[] { "CustomersPage.xaml" },
        new object[] { "InvoicesListPage.xaml" },
        new object[] { "ReturnsPage.xaml" },
        new object[] { "ReceivablesPage.xaml" },
        new object[] { "DevicesPage.xaml" },
        new object[] { "StatesPage.xaml" },
        new object[] { "AccountingPage.xaml" },
    };

    public static IEnumerable<object[]> FormPages() => new[]
    {
        new object[] { "ProductEditorPage.xaml" },
        new object[] { "SettingsPage.xaml" },
        new object[] { "MainPage.xaml" },
    };

    [Theory]
    [MemberData(nameof(ListPages))]
    public void ListPageContentIsCentredAndAtMost1180(string file) =>
        AssertContainer(file, expectedMaxWidth: "1180");

    [Theory]
    [MemberData(nameof(FormPages))]
    public void FormPageContentIsCentredAndAtMost960(string file) =>
        AssertContainer(file, expectedMaxWidth: "960");

    private static void AssertContainer(string file, string expectedMaxWidth)
    {
        var root = XDocument.Load(Path.Combine(FindRepoRoot(), "src", "Kandoo.App", file));
        var container = root.Descendants()
            .FirstOrDefault(element => element.Attribute("MaximumWidthRequest") is not null);

        Assert.True(container is not null, $"{file}: no content container with MaximumWidthRequest.");
        Assert.Equal(expectedMaxWidth, container!.Attribute("MaximumWidthRequest")!.Value);
        Assert.Equal("Center", container.Attribute("HorizontalOptions")!.Value);

        var padding = container.Attribute("Padding")!.Value;
        var first = int.Parse(padding.Split(',')[0], System.Globalization.CultureInfo.InvariantCulture);
        Assert.True(first >= 40, $"{file}: horizontal padding {first} is under the 40 px clearance rule.");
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
