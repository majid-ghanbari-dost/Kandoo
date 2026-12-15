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

    /// <summary>
    /// The labels the shop reads on the Settings card. A technical string may reach the developer
    /// rows (DiagnosticsCard / StatusDevDetails / LogsDirectoryRow, all gated on DevToolsGate) but
    /// never one of these.
    /// </summary>
    private static readonly string[] StoreFacingSettingsLabels =
    {
        "ErrorDetailLabel", "StatusLabel", "ServiceStateValueLabel", "HubLastSyncValueLabel",
        "HubLastBackupValueLabel", "HubFreeDiskValueLabel", "AppVersionStatusLabel",
        "UpdateDownloadStatusLabel", "ReportCopiedLabel", "CopyStatusLabel",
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
        // A variable-based leak bypasses the literal scan, so forbid the assignment shape itself.
        var code = LineComment.Replace(Read(file), string.Empty);
        Assert.DoesNotMatch(new Regex(@"\.Text\s*=\s*exception\.Message\s*;"), code);
        Assert.DoesNotMatch(new Regex("\\.Text\\s*=\\s*\\$\"[^\"]*\\{exception\\.Message\\}"), code);
    }

    [Fact]
    public void SettingsErrorCardUsesTheSharedSentencesInsteadOfTheExceptionText()
    {
        var code = Read("SettingsPage.xaml.cs");
        Assert.Contains("HubServiceMessages.UnavailableSubtitle", code, StringComparison.Ordinal);
        Assert.Contains("HubServiceMessages.UnexpectedSubtitle", code, StringComparison.Ordinal);
        Assert.Contains("StorePageDiagnostics.RecordPageError", code, StringComparison.Ordinal);
    }

    [Fact]
    public void NoStoreLabelPrintsARedactedExceptionMessage()
    {
        // T-006: redaction only removes secrets. A redacted exception is still an English technical
        // string ("Connection refused (localhost:[REDACTED])"), so the labels allowed to receive one
        // are exactly the rows inside the DevToolsGate containers.
        var code = Read("SettingsPage.xaml.cs");
        var linesWithException = string.Join('\n', code
            .Split('\n')
            .Where(line => line.Contains("RedactSecrets(exception.Message)", StringComparison.Ordinal)));

        Assert.Contains("DiagnosticsStatusLabel.Text", linesWithException, StringComparison.Ordinal);

        foreach (var storeLabel in StoreFacingSettingsLabels)
        {
            // word-boundary safe: «DiagnosticsStatusLabel» must not trip the «StatusLabel» entry.
            Assert.DoesNotMatch(new Regex($"(?<![\\w.]){storeLabel}\\.Text"), linesWithException);
        }

        // The store line keeps a Persian sentence, and the detail still reaches the report.
        Assert.Contains("بررسی نسخه ممکن نشد.", code, StringComparison.Ordinal);
        Assert.Contains("DiagnosticsCard.IsVisible = DevToolsGate.Enabled;", code, StringComparison.Ordinal);
        Assert.Contains("StatusDevDetails.IsVisible = DevToolsGate.Enabled;", code, StringComparison.Ordinal);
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
