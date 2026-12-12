using System.Text.RegularExpressions;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// M-027 §3 + M-025 §4 gates for the C-WIN-B store screens: a store owner must never read the word
/// «هاب», an HTTP status, a port, a local path or a raw exception message on a products/customers/
/// returns/settings/devices/states/accounting screen. The technical text belongs in the copied
/// error report, which every one of these pages already offers.
/// </summary>
/// <remarks>
/// The scan reads the shipped XAML and code-behind and ignores <c>//</c> comments, so a developer
/// note may still say "Hub" while the store never sees it. Before this gate the states screen
/// printed «ارتباط با هاب برقرار است (http://127.0.0.1:54573/health — HTTP 200)» and the returns
/// screen «(HTTP 404)».
/// </remarks>
public sealed class CWinBStoreFacingCopyTests
{
    private static readonly string[] Pages =
    {
        "ProductsPage", "ProductEditorPage", "CustomersPage", "ReturnsPage", "ReceivablesPage",
        "DevicesPage", "StatesPage", "AccountingPage", "SettingsPage",
    };

    private static readonly Regex StringLiteral = new("\"([^\"\\n]*)\"", RegexOptions.Compiled);
    private static readonly Regex LineComment = new(@"//[^\n]*", RegexOptions.Compiled);

    public static IEnumerable<object[]> PageFiles() =>
        Pages.SelectMany(page => new[] { $"{page}.xaml", $"{page}.xaml.cs" }).Select(file => new object[] { file });

    [Theory]
    [MemberData(nameof(PageFiles))]
    public void NoStoreScreenSaysHub(string file)
    {
        foreach (var literal in VisibleLiterals(file))
        {
            Assert.DoesNotContain("هاب", literal, StringComparison.Ordinal);
        }
    }

    [Theory]
    [MemberData(nameof(PageFiles))]
    public void NoStoreScreenPrintsATechnicalValue(string file)
    {
        // XAML attribute values are names and resource keys, not screen copy: the service wording
        // scan above already covers the text they carry.
        if (file.EndsWith(".xaml", StringComparison.Ordinal))
        {
            return;
        }

        foreach (var literal in VisibleLiterals(file))
        {
            Assert.DoesNotContain("HTTP ", literal, StringComparison.Ordinal);
            Assert.DoesNotContain("localhost", literal, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void StatesScreenUsesTheSharedServiceStoryAndKeepsTheDetailInTheReport()
    {
        var code = Read("StatesPage.xaml.cs");
        Assert.Contains("ارتباط با سرویس کندو برقرار است.", code, StringComparison.Ordinal);
        Assert.Contains("سرویس کندو پاسخ درستی نداد.", code, StringComparison.Ordinal);
        Assert.Contains("کپی گزارش انجام نشد.", code, StringComparison.Ordinal);
        // the probe URL and the exception still reach support, through the diagnostics record
        Assert.Contains("StorePageDiagnostics.RecordPageError", code, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(PageFiles))]
    public void NoStoreScreenAssignsAnExceptionMessageToAVisibleLabel(string file)
    {
        // T-005 audit (2026-12-10): the literal scan above cannot see `Label.Text = exception.Message`
        // because the leak is a variable, not a string. It reached the store once already — the
        // Settings error card printed the raw .NET text under «سرویس کندو در دسترس نیست» — so the
        // assignment shape itself is now forbidden on every C-WIN-B page.
        var code = LineComment.Replace(Read(file), string.Empty);
        Assert.DoesNotMatch(new Regex(@"\.Text\s*=\s*exception\.Message\s*;"), code);
        Assert.DoesNotMatch(new Regex("\\.Text\\s*=\\s*\\$\"[^\"]*\\{exception\\.Message\\}"), code);
    }

    [Fact]
    public void SettingsErrorCardUsesTheSharedSentencesInsteadOfTheExceptionText()
    {
        var code = Read("SettingsPage.xaml.cs");
        // The card is store-facing; the technical string stays in _lastError / the copied report.
        Assert.Contains("HubServiceMessages.UnavailableSubtitle", code, StringComparison.Ordinal);
        Assert.Contains("HubServiceMessages.UnexpectedSubtitle", code, StringComparison.Ordinal);
        Assert.Contains("StorePageDiagnostics.RecordPageError", code, StringComparison.Ordinal);
    }

    private static IEnumerable<string> VisibleLiterals(string file)
    {
        var text = LineComment.Replace(Read(file), string.Empty);
        foreach (Match match in StringLiteral.Matches(text))
        {
            yield return match.Groups[1].Value;
        }
    }

    private static string Read(string file) =>
        File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "Kandoo.App", file));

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
