using System.Text;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// M-027 §3 (PM decision, 2026-12-06): the store-facing Settings page keeps one line each —
/// service status (running / not running), last sync time, last backup time, disk space — plus a
/// «کپی گزارش» button. The version hash, the cloud queue detail and the log folder move behind the
/// dev flag and into the copied report, and «هاب» becomes «سرویس کندو» in every store-facing string.
/// </summary>
public sealed class M027SettingsStoreSurfaceTests
{
    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "src", "Kandoo.App", "Resources", "DesignTokens.xaml")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Could not locate Kandoo repository root from test base directory.");
    }

    private static string SettingsXaml() =>
        File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "Kandoo.App", "SettingsPage.xaml"), Encoding.UTF8);

    private static string SettingsCodeBehind() =>
        File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "Kandoo.App", "SettingsPage.xaml.cs"), Encoding.UTF8);

    [Fact]
    public void StoreStatusCardKeepsTheFourLinesAndTheCopyReportButton()
    {
        var xaml = SettingsXaml();

        Assert.Contains("x:Name=\"HubStatusCard\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Text=\"وضعیت سرویس کندو\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Text=\"وضعیت سرویس\"", xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"ServiceStateValueLabel\"", xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"HubLastSyncValueLabel\"", xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"HubLastBackupValueLabel\"", xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"HubFreeDiskValueLabel\"", xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"CopyStatusReportButton\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Text=\"کپی گزارش\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Clicked=\"OnCopyStatusReportClicked\"", xaml, StringComparison.Ordinal);
    }

    /// <summary>Returns the element that contains <paramref name="index"/>, closed at its matching tag.</summary>
    private static string SliceElement(string xaml, int index, string elementName)
    {
        var bodyStart = xaml.IndexOf('>', index) + 1;
        var depth = 1;
        var cursor = bodyStart;
        while (depth > 0)
        {
            var open = xaml.IndexOf($"<{elementName}", cursor, StringComparison.Ordinal);
            var close = xaml.IndexOf($"</{elementName}>", cursor, StringComparison.Ordinal);
            Assert.True(close > 0, $"no closing tag for {elementName}");
            if (open >= 0 && open < close)
            {
                depth++;
                cursor = open + 1;
                continue;
            }

            depth--;
            if (depth == 0)
            {
                return xaml[bodyStart..close];
            }

            cursor = close + 1;
        }

        return xaml[bodyStart..];
    }

    [Fact]
    public void VersionQueueAndLogFolderAreBehindTheDevFlag()
    {
        var xaml = SettingsXaml();

        var devBlockAt = xaml.IndexOf("x:Name=\"StatusDevDetails\"", StringComparison.Ordinal);
        Assert.True(devBlockAt > 0, "the developer detail block must exist");
        // M-028: slice to the MATCHING close tag. The block contains nested VerticalStackLayouts
        // (the sync row), so the first close tag belongs to a child, not to the block itself.
        var devBlock = SliceElement(xaml, devBlockAt, "VerticalStackLayout");
        Assert.Contains("IsVisible=\"False\"", xaml[devBlockAt..(devBlockAt + 200)], StringComparison.Ordinal);
        Assert.Contains("x:Name=\"HubVersionValueLabel\"", devBlock, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"SyncChipLabel\"", devBlock, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"SyncDetailValueLabel\"", devBlock, StringComparison.Ordinal);

        Assert.Contains("x:Name=\"LogsDirectoryRow\"", xaml, StringComparison.Ordinal);
        var logsRowAt = xaml.IndexOf("x:Name=\"LogsDirectoryRow\"", StringComparison.Ordinal);
        Assert.Contains("IsVisible=\"False\"", xaml[logsRowAt..(logsRowAt + 200)], StringComparison.Ordinal);
    }

    [Fact]
    public void CodeBehindGatesTheDevDetailAndBuildsTheCopiedReport()
    {
        var code = SettingsCodeBehind();

        Assert.Contains("StatusDevDetails.IsVisible = DevToolsGate.Enabled;", code, StringComparison.Ordinal);
        Assert.Contains("LogsDirectoryRow.IsVisible = DevToolsGate.Enabled;", code, StringComparison.Ordinal);

        // The copied report carries what the store screen hides.
        Assert.Contains("گزارش وضعیت کندو", code, StringComparison.Ordinal);
        Assert.Contains("وضعیت سرویس", code, StringComparison.Ordinal);
        Assert.Contains("صف همگام‌سازی ابر", code, StringComparison.Ordinal);
        Assert.Contains("پوشه گزارش‌ها", code, StringComparison.Ordinal);
        Assert.Contains("Clipboard.Default.SetTextAsync(BuildStatusReport())", code, StringComparison.Ordinal);
    }

    [Fact]
    public void ServiceStateIsStatedHonestly()
    {
        var code = SettingsCodeBehind();

        Assert.Contains("ServiceStateValueLabel.Text = \"در حال اجرا\";", code, StringComparison.Ordinal);
        Assert.Contains("ServiceStateValueLabel.Text = \"در حال اجرا نیست\";", code, StringComparison.Ordinal);
        // The default is not a claim: it says the state is unknown until the Hub answers.
        Assert.Contains("Text=\"نامعلوم\"", SettingsXaml(), StringComparison.Ordinal);
    }

    [Fact]
    public void EveryStoreFacingHubStringSaysKandooService()
    {
        var xaml = SettingsXaml();
        var code = SettingsCodeBehind();

        foreach (var removed in new[]
                 {
                     "وضعیت هاب",
                     "بررسی وضعیت هاب",
                     "ارتباط با هاب قطع است",
                     "اتصال به هاب",
                     "از هاب"
                 })
        {
            Assert.DoesNotContain(removed, code, StringComparison.Ordinal);
        }

        Assert.Contains("سرویس کندو", code, StringComparison.Ordinal);
        Assert.Contains("Text=\"سرویس کندو در دسترس نیست\"", xaml, StringComparison.Ordinal);
    }
}
