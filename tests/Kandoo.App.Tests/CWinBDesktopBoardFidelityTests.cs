using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// Automated desktop board-fidelity and RTL/chrome gate for all 13 C-WIN-B
/// <c>docs/design/*.dc.html</c> boards and 9 <c>src/Kandoo.App/*Page.xaml</c> screens.
/// </summary>
public sealed class CWinBDesktopBoardFidelityTests
{
    private static readonly Regex TitleTagRegex = new(
        @"<title>.*?</title>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex StyleTagRegex = new(
        @"<style.*?</style>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex ScriptTagRegex = new(
        @"<script.*?</script>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex HtmlTagRegex = new(
        @"<[^>]+>",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static IEnumerable<object[]> DesktopBoardsAndSources()
    {
        yield return new object[]
        {
            "Products.dc.html",
            new[] { "ProductsPage.xaml", "ProductsPage.xaml.cs", "Logic/ProductRow.cs" }
        };
        yield return new object[]
        {
            "Product.dc.html",
            new[] { "ProductEditorPage.xaml", "ProductEditorPage.xaml.cs" }
        };
        yield return new object[]
        {
            "Product-Edit.dc.html",
            new[] { "ProductEditorPage.xaml", "ProductEditorPage.xaml.cs" }
        };
        yield return new object[]
        {
            "Customers.dc.html",
            new[] { "CustomersPage.xaml", "CustomersPage.xaml.cs" }
        };
        yield return new object[]
        {
            "Receivables.dc.html",
            new[] { "ReceivablesPage.xaml", "ReceivablesPage.xaml.cs" }
        };
        yield return new object[]
        {
            "Return.dc.html",
            new[] { "ReturnsPage.xaml", "ReturnsPage.xaml.cs" }
        };
        yield return new object[]
        {
            "Settings.dc.html",
            new[] { "SettingsPage.xaml", "SettingsPage.xaml.cs" }
        };
        yield return new object[]
        {
            "Devices.dc.html",
            new[] { "DevicesPage.xaml", "DevicesPage.xaml.cs" }
        };
        yield return new object[]
        {
            "Accounting.dc.html",
            new[] { "AccountingPage.xaml", "AccountingPage.xaml.cs" }
        };
        yield return new object[]
        {
            "Sales-Report.dc.html",
            new[] { "AccountingPage.xaml", "AccountingPage.xaml.cs" }
        };
        yield return new object[]
        {
            "Inventory-Value.dc.html",
            new[] { "AccountingPage.xaml", "AccountingPage.xaml.cs" }
        };
        yield return new object[]
        {
            "Pro-View.dc.html",
            new[] { "AccountingPage.xaml", "AccountingPage.xaml.cs" }
        };
        yield return new object[]
        {
            "States.dc.html",
            new[] { "StatesPage.xaml", "StatesPage.xaml.cs" }
        };
    }

    [Theory]
    [MemberData(nameof(DesktopBoardsAndSources))]
    public void DesktopBoard_EveryNonPlaceholderPersianPhraseExistsInShippedScreen(
        string boardFileName,
        string[] appRelativeFiles)
    {
        var repoRoot = FindRepoRoot();
        var boardPath = Path.Combine(repoRoot, "docs", "design", boardFileName);
        Assert.True(File.Exists(boardPath), $"Missing design board: {boardPath}");

        var boardPhrases = ExtractBoardPhrases(File.ReadAllText(boardPath, Encoding.UTF8));
        Assert.NotEmpty(boardPhrases);

        var appDir = Path.Combine(repoRoot, "src", "Kandoo.App");
        var combinedBuilder = new StringBuilder();
        foreach (var rel in appRelativeFiles)
        {
            var fullPath = Path.Combine(appDir, rel.Replace('/', Path.DirectorySeparatorChar));
            Assert.True(File.Exists(fullPath), $"Missing implementation file: {fullPath}");
            combinedBuilder.AppendLine(File.ReadAllText(fullPath, Encoding.UTF8));
        }

        combinedBuilder.AppendLine(
            File.ReadAllText(Path.Combine(appDir, "StoreSidebarHelper.cs"), Encoding.UTF8));

        var normalizedCombined = NormalizePersianOrthography(combinedBuilder.ToString());

        foreach (var phrase in boardPhrases)
        {
            // M-024 §1 (PO ruling 2026-12-05) OVERRIDES Settings.dc.html: the SMS panel
            // (Faraz-branded title, on/off toggle, access key, sender line, panel balance,
            // test send) is REMOVED from the store UI — SMS config lives in the Cloud admin
            // page. These board phrases must NOT appear in the shipped screen anymore.
            // (PM updates the board afterwards; agents do not edit docs/design/.)
            if (boardFileName == "Settings.dc.html" && phrase is
                    "پیامک (فراز اس‌ام‌اس)" or
                    "ارسال پیامک فاکتور فعال باشد" or
                    "کلید دسترسی" or
                    "خط فرستنده" or
                    "موجودی پنل" or
                    "ارسال آزمایشی به شماره‌ی من")
            {
                Assert.DoesNotContain(
                    NormalizePersianOrthography(phrase), normalizedCombined, StringComparison.Ordinal);
                continue;
            }

            // Stage-2 PO copy supersedes these board phrases; continue to enforce
            // the approved replacement rather than silently exempting them.
            var expected = (boardFileName, phrase) switch
            {
                ("Settings.dc.html", "وضعیت هاب") => "وضعیت سرویس کندو",
                ("Products.dc.html", "ورود از هلو") => "دریافت اطلاعات از نرم‌افزار دیگر",
                // M-027 §3 (PM 2026-12-06) renames the store-facing service: the word «هاب» is
                // replaced by «سرویس کندو» in every store-facing string. The board is PM-owned and
                // is updated afterwards, so the gate enforces the approved replacement.
                ("Settings.dc.html", "وضعیت هاب") => "وضعیت سرویس کندو",
                // M-025 §4 / M-027 §3: the states screen no longer names the Hub on the surface
                // the store reads; the board phrase is enforced as its approved replacement.
                ("States.dc.html", "ارتباط با هاب قطع است") => "ارتباط با سرویس کندو برقرار نشد",
                // M-028 §4/§7 (PO 2026-12-06): the row the board calls «کد قدیمی» is the barcode
                // field now, and the stock reason stopped being mandatory. The board is PM-owned
                // and is updated afterwards, so the gate enforces the approved replacement.
                ("Product-Edit.dc.html", "دلیل (الزامی)") => "دلیل (اختیاری)",
                ("Inventory-Value.dc.html", "موجودی «تأییدنشده» (مثلاً واردشده از هلو) با علامت جدا نشان داده می‌شود و تا شمارش انبار در ارزش قطعی نمی‌آید.") =>
                    "موجودی «تأییدنشده» (واردشده از نرم‌افزار دیگر) با علامت جدا نشان داده می‌شود و تا شمارش انبار در ارزش قطعی نمی‌آید.",
                _ => phrase
            };
            var normalizedPhrase = NormalizePersianOrthography(expected);
            Assert.Contains(normalizedPhrase, normalizedCombined, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void AllCWinBPages_EnforceRtlPageStyleRightSideNavigationAndCleanXaml()
    {
        var repoRoot = FindRepoRoot();
        var appDir = Path.Combine(repoRoot, "src", "Kandoo.App");

        var tokensRaw = File.ReadAllText(
            Path.Combine(appDir, "Resources", "DesignTokens.xaml"),
            Encoding.UTF8);
        Assert.Contains("x:Key=\"PageStyle\"", tokensRaw, StringComparison.Ordinal);
        Assert.Contains("Property=\"FlowDirection\" Value=\"RightToLeft\"", tokensRaw, StringComparison.Ordinal);

        string[] pageFiles =
        {
            "ProductsPage.xaml",
            "ProductEditorPage.xaml",
            "CustomersPage.xaml",
            "ReceivablesPage.xaml",
            "ReturnsPage.xaml",
            "SettingsPage.xaml",
            "DevicesPage.xaml",
            "AccountingPage.xaml",
            "StatesPage.xaml",
            "ReviewQueuePage.xaml"
        };

        var xNs = XNamespace.Get("http://schemas.microsoft.com/winfx/2009/xaml");

        foreach (var pageFile in pageFiles)
        {
            var path = Path.Combine(appDir, pageFile);
            var raw = File.ReadAllText(path, Encoding.UTF8);

            Assert.DoesNotContain("<RoundRectangle", raw, StringComparison.Ordinal);
            Assert.DoesNotContain("TabIndex=", raw, StringComparison.Ordinal);

            var doc = XDocument.Parse(raw);
            var root = doc.Root;
            Assert.NotNull(root);
            Assert.Equal("{StaticResource PageStyle}", root!.Attribute("Style")?.Value);

            var seenNames = new HashSet<string>(StringComparer.Ordinal);
            foreach (var elem in doc.Descendants())
            {
                var xName = elem.Attribute(xNs + "Name")?.Value;
                if (!string.IsNullOrEmpty(xName))
                {
                    Assert.True(seenNames.Add(xName), $"Duplicate x:Name '{xName}' in {pageFile}");
                }
            }

            // Under PageStyle FlowDirection="RightToLeft", ColumnDefinitions="Auto,*" with
            // SidebarHost in Grid.Column="0" places the store sidebar on the right edge of the window.
            Assert.Contains("ColumnDefinitions=\"Auto,*\"", raw, StringComparison.Ordinal);
            Assert.Contains("SidebarHost", seenNames);
        }
    }

    [Fact]
    public void CWinBDesktopWindowChrome_KeepsLtrWindowTitleBarButtonsOnRightWhilePagesStayRtl()
    {
        var repoRoot = FindRepoRoot();
        var appDir = Path.Combine(repoRoot, "src", "Kandoo.App");

        var appCs = File.ReadAllText(Path.Combine(appDir, "App.xaml.cs"), Encoding.UTF8);
        Assert.Contains("window.FlowDirection = FlowDirection.LeftToRight;", appCs, StringComparison.Ordinal);

        var designTokens = File.ReadAllText(Path.Combine(appDir, "Resources", "DesignTokens.xaml"), Encoding.UTF8);
        Assert.Contains("<Style x:Key=\"PageStyle\" TargetType=\"ContentPage\">", designTokens, StringComparison.Ordinal);
        Assert.Contains("<Setter Property=\"FlowDirection\" Value=\"RightToLeft\" />", designTokens, StringComparison.Ordinal);

        string[] cWinBPageFiles =
        {
            "ProductsPage.xaml.cs",
            "ProductEditorPage.xaml.cs",
            "CustomersPage.xaml.cs",
            "ReceivablesPage.xaml.cs",
            "ReturnsPage.xaml.cs",
            "SettingsPage.xaml.cs",
            "DevicesPage.xaml.cs",
            "AccountingPage.xaml.cs",
            "StatesPage.xaml.cs"
        };

        foreach (var pageCs in cWinBPageFiles)
        {
            var code = File.ReadAllText(Path.Combine(appDir, pageCs), Encoding.UTF8);
            Assert.DoesNotContain("Window.FlowDirection", code, StringComparison.Ordinal);
        }
    }

    private static IReadOnlyList<string> ExtractBoardPhrases(string htmlRaw)
    {
        var stripped = TitleTagRegex.Replace(htmlRaw, string.Empty);
        stripped = StyleTagRegex.Replace(stripped, string.Empty);
        stripped = ScriptTagRegex.Replace(stripped, string.Empty);
        stripped = HtmlTagRegex.Replace(stripped, "\n");

        var results = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var line in stripped.Split('\n'))
        {
            var decoded = WebUtility.HtmlDecode(line).Replace('\u00A0', ' ').Trim();
            if (string.IsNullOrWhiteSpace(decoded))
            {
                continue;
            }

            if (decoded.Contains('[', StringComparison.Ordinal) ||
                decoded.Contains(']', StringComparison.Ordinal) ||
                decoded is "+" or "−" or "×" or "—")
            {
                continue;
            }

            if (seen.Add(decoded))
            {
                results.Add(decoded);
            }
        }

        return results;
    }

    private static string NormalizePersianOrthography(string text) =>
        text.Replace("\u0654\u0647", "\u0647\u0654", StringComparison.Ordinal)
            .Replace("ه‌ی", "هٔ", StringComparison.Ordinal)
            .Replace("ه ی", "هٔ", StringComparison.Ordinal)
            .Replace('\u00A0', ' ')
            .Trim();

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
