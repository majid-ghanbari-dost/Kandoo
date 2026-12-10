using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// Board-geometry pins from the 2026-12-07 customer UI fidelity pass
/// (docs/audits/customer-ui-fidelity.md): every element-local board delta that was
/// fixed is re-asserted here so it cannot silently drift back. Values come from the
/// board CSS classes (Customer-Empty/Detail `.c` radius 12, detail `.b` buttons
/// 8/48, `.k` rows at the inherited 16px, header back 22 / title 20).
/// </summary>
public sealed class CustomerBoardGeometryTests
{
    [Fact]
    public void Customer_Empty_Card_And_Search_Wrap_Keep_Board_Radius_12()
    {
        var xaml = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/CustomerInvoicesPage.xaml"));
        // Customer-Empty `.c` + Customer-Invoices-v2 `.ip` wrapper: border-radius 12px.
        Assert.Equal(2, Count(xaml, "CornerRadius=\"12\""));
        Assert.DoesNotContain("CornerRadius=\"16\"", xaml); // Customer-Invoices-v2 `.cd` (16) is the invoice card, built in code-behind.
    }

    [Fact]
    public void Customer_Detail_Board_Geometry_Matches_Its_Board()
    {
        // Normalize line endings: the Windows checkout may materialize CRLF, and the
        // two-attribute pins below span lines.
        var xaml = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/CustomerInvoiceDetailPage.xaml")).Replace("\r\n", "\n");

        // `.c` cards (facts + items + gaps): radius 12, never 16.
        Assert.Equal(3, Count(xaml, "CornerRadius=\"12\""));
        Assert.DoesNotContain("CornerRadius=\"16\"", xaml);

        // `.b` buttons (cream + honey): radius 8, min-height 48.
        Assert.Equal(2, Count(xaml, "CornerRadius\" Value=\"8\""));
        Assert.Equal(2, Count(xaml, "MinimumHeightRequest\" Value=\"48\""));
        Assert.DoesNotContain("MinimumHeightRequest\" Value=\"50\"", xaml);

        // Header: back glyph 22px, title 20px (its own board's header metrics). Each value is
        // unique on the page and bound to its named element (pins survive re-indentation).
        Assert.Contains("x:Name=\"BackButton\"", xaml);
        Assert.Contains("Text=\"‹\"", xaml);
        Assert.Equal(1, Count(xaml, "FontSize=\"22\""));
        Assert.Contains("x:Name=\"HeaderTitle\"", xaml);
        Assert.Equal(1, Count(xaml, "FontSize=\"20\""));

        // `.k` rows at the inherited 16px: summary label 16 muted, item label 16 ink, value 16 bold.
        Assert.Contains("x:Key=\"RowLabelStyle\"", xaml);
        Assert.Contains("x:Key=\"ItemTextStyle\"", xaml);
        Assert.Contains("x:Key=\"RowValueStyle\"", xaml);
    }

    private static int Count(string haystack, string needle)
    {
        var count = 0;
        for (var at = haystack.IndexOf(needle, StringComparison.Ordinal); at >= 0; at = haystack.IndexOf(needle, at + needle.Length, StringComparison.Ordinal))
            count++;
        return count;
    }
}
