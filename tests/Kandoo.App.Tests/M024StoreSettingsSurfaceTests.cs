using System.Text;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// M-024 §1 (PO ruling 2026-12-05, final store-visible Settings surface):
/// Backup + Printing (default printer name only) + Hub status — nothing else.
/// The SMS panel and the Capture panel are removed from the store UI; diagnostics and
/// developer tools are visible only in a debug build or with <c>KANDOO_DEV=1</c>, and a
/// release build never displays a token or session id. Internal services and stored
/// settings must NOT be broken by the UI removal.
/// </summary>
public sealed class M024StoreSettingsSurfaceTests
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

    private static string AppDir => Path.Combine(FindRepoRoot(), "src", "Kandoo.App");

    private static string SettingsXaml() =>
        File.ReadAllText(Path.Combine(AppDir, "SettingsPage.xaml"), Encoding.UTF8);

    private static string SettingsCodeBehind() =>
        File.ReadAllText(Path.Combine(AppDir, "SettingsPage.xaml.cs"), Encoding.UTF8);

    [Fact]
    public void SettingsStoreUi_SmsPanelFullyRemoved()
    {
        var xaml = SettingsXaml();
        string[] removed =
        {
            "SmsCard", "SmsEnabledCheckBox", "SmsApiKeyEntry", "SmsSenderLineEntry",
            "SmsTestPhoneEntry", "SmsBalanceValueLabel", "SaveSmsSettingsButton",
            "SendTestSmsButton", "OutboxValueLabel",
            "کلید دسترسی", "خط فرستنده", "موجودی پنل", "ارسال آزمایشی",
            "ارسال پیامک فاکتور فعال باشد", "فراز"
        };
        foreach (var marker in removed)
        {
            Assert.DoesNotContain(marker, xaml, StringComparison.Ordinal);
        }

        // And the code-behind no longer wires any SMS panel control or test-send flow.
        var cs = SettingsCodeBehind();
        Assert.DoesNotContain("OnSaveSmsClicked", cs, StringComparison.Ordinal);
        Assert.DoesNotContain("OnSendTestSmsClicked", cs, StringComparison.Ordinal);
    }

    [Fact]
    public void SettingsStoreUi_CapturePanelAndDefaultPrintRemoved_PrinterNameKept()
    {
        var xaml = SettingsXaml();
        string[] removed =
        {
            "CaptureEnabledCheckBox", "SpoolDirectoryEntry", "CaptureDirectoryEntry",
            "CaptureQueueCountLabel", "DefaultPrintCheckBox", "PrinterCaptureCard",
            "دریافت خودکار چاپ", "پوشهٔ اسپول چاپگر", "پوشهٔ ذخیرهٔ چاپ‌های دریافتی",
            "چاپ کاغذی فاکتور مشتری به صورت پیش‌فرض"
        };
        foreach (var marker in removed)
        {
            Assert.DoesNotContain(marker, xaml, StringComparison.Ordinal);
        }

        // M-024 §3: Settings keeps ONLY the (default) printer name.
        Assert.Contains("x:Name=\"PrinterCard\"", xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"PrinterNameEntry\"", xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"SavePrinterButton\"", xaml, StringComparison.Ordinal);

        // The count of waiting prints lives in the review queue, not in Settings.
        var cs = SettingsCodeBehind();
        Assert.DoesNotContain("RefreshCaptureManifestSummary", cs, StringComparison.Ordinal);
    }

    [Fact]
    public void SettingsStoreUi_RetainedCardsAreHubStatusStoreProfileBackupPrinter()
    {
        var xaml = SettingsXaml();
        Assert.Contains("x:Name=\"HubStatusCard\"", xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"StoreProfileCard\"", xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"BackupCard\"", xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"PrinterCard\"", xaml, StringComparison.Ordinal);

        // The read-only Hub-status SMS row (status, not configuration) stays part of
        // the Hub status card; only the configuration panel was removed.
        Assert.Contains("x:Name=\"HubSmsStateValueLabel\"", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void DiagnosticsCard_HiddenByDefault_AndGatedOnDebugBuildOrKandooDevFlag()
    {
        var xaml = SettingsXaml();

        // Default = hidden, so a release build shows none of it even if code never runs.
        var cardIndex = xaml.IndexOf("x:Name=\"DiagnosticsCard\"", StringComparison.Ordinal);
        Assert.True(cardIndex >= 0, "DiagnosticsCard must still exist (hidden) in SettingsPage.xaml");
        var cardTag = xaml.Substring(cardIndex, 220);
        Assert.Contains("IsVisible=\"False\"", cardTag, StringComparison.Ordinal);

        // The code-behind unhides it only through the dev gate.
        var cs = SettingsCodeBehind();
        Assert.Contains("DiagnosticsCard.IsVisible = DevToolsGate.Enabled;", cs, StringComparison.Ordinal);

        // The gate itself: DEBUG builds always on; release requires KANDOO_DEV=1 exactly.
        var gate = File.ReadAllText(Path.Combine(AppDir, "DevToolsGate.cs"), Encoding.UTF8);
        Assert.Contains("#if DEBUG", gate, StringComparison.Ordinal);
        Assert.Contains("\"KANDOO_DEV\"", gate, StringComparison.Ordinal);
        Assert.Contains("GetEnvironmentVariable", gate, StringComparison.Ordinal);
        Assert.Contains("\"1\"", gate, StringComparison.Ordinal);
    }

    [Fact]
    public void ReleaseSurface_NeverDisplaysTokenOrSessionId()
    {
        var xaml = SettingsXaml();

        // Settings: the token entry lives inside the (hidden-by-default) diagnostics card.
        var tokenIndex = xaml.IndexOf("DiagnosticsTokenEntry", StringComparison.Ordinal);
        var cardIndex = xaml.IndexOf("x:Name=\"DiagnosticsCard\"", StringComparison.Ordinal);
        Assert.True(tokenIndex > cardIndex, "token entry must be inside the dev-gated diagnostics card");

        // Review queue: the raw session-token field lives inside DataSourceDevSection,
        // which is hidden by default and unhidden only by DevToolsGate in the constructor.
        var reviewXaml = File.ReadAllText(Path.Combine(AppDir, "ReviewQueuePage.xaml"), Encoding.UTF8);
        var devSectionIndex = reviewXaml.IndexOf("x:Name=\"DataSourceDevSection\"", StringComparison.Ordinal);
        var reviewTokenIndex = reviewXaml.IndexOf("SessionTokenEntry", StringComparison.Ordinal);
        Assert.True(devSectionIndex >= 0, "ReviewQueuePage must wrap dev tooling in DataSourceDevSection");
        Assert.Contains(
            "IsVisible=\"False\"",
            reviewXaml.Substring(devSectionIndex, 200),
            StringComparison.Ordinal);
        Assert.True(reviewTokenIndex > devSectionIndex, "session token entry must be inside the dev-gated section");
        var reviewCs = File.ReadAllText(Path.Combine(AppDir, "ReviewQueuePage.xaml.cs"), Encoding.UTF8);
        Assert.Contains("DataSourceDevSection.IsVisible = DevToolsGate.Enabled;", reviewCs, StringComparison.Ordinal);

        // No other page surfaces a session id or token field at all.
        foreach (var page in Directory.GetFiles(AppDir, "*Page.xaml"))
        {
            var content = File.ReadAllText(page, Encoding.UTF8);
            if (content.Contains("TokenEntry", StringComparison.Ordinal) ||
                content.Contains("SessionId", StringComparison.Ordinal))
            {
                Assert.True(
                    page.EndsWith("SettingsPage.xaml", StringComparison.Ordinal) ||
                    page.EndsWith("ReviewQueuePage.xaml", StringComparison.Ordinal),
                    $"Unexpected token/session field in {Path.GetFileName(page)}");
            }
        }

        // The diagnostic bundle and error reports pass every field through secret redaction.
        var diagnostics = File.ReadAllText(
            Path.Combine(AppDir, "Logic", "StorePageDiagnostics.cs"), Encoding.UTF8);
        Assert.Contains("RedactSecrets", diagnostics, StringComparison.Ordinal);
    }

    [Fact]
    public void InternalServices_SmsAndCaptureSettingsSurviveUiRemoval()
    {
        // The persisted record keeps the SMS/capture/default-print fields (JSON keys unchanged),
        // so removing the store UI must not wipe or break internal configuration.
        var store = File.ReadAllText(
            Path.Combine(AppDir, "Logic", "StoreLocalSettingsStore.cs"), Encoding.UTF8);
        Assert.Contains("sms_enabled", store, StringComparison.Ordinal);
        Assert.Contains("sms_sender_line", store, StringComparison.Ordinal);
        Assert.Contains("capture_enabled", store, StringComparison.Ordinal);
        Assert.Contains("spool_directory", store, StringComparison.Ordinal);
        Assert.Contains("capture_directory", store, StringComparison.Ordinal);
        Assert.Contains("default_print_customer_invoice", store, StringComparison.Ordinal);

        // Saves from Settings carry the stored values over instead of resetting them.
        var cs = SettingsCodeBehind();
        Assert.Contains("_loadedRecord?.SmsEnabled", cs, StringComparison.Ordinal);
        Assert.Contains("_loadedRecord?.CaptureEnabled", cs, StringComparison.Ordinal);
        Assert.Contains("_loadedRecord?.DefaultPrintCustomerInvoice", cs, StringComparison.Ordinal);

        // The demo outbox keeps working with no UI: the provider still ships and is used by the Hub.
        Assert.True(File.Exists(Path.Combine(FindRepoRoot(), "src", "Kandoo.Core", "DemoSmsProvider.cs")));
    }
}
