using System.Text;
using System.Text.Json;
using Kandoo.App;
using Xunit;

namespace Kandoo.App.Tests;

public sealed class CWinBDiagnosticsAndReturnsHardeningTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(
        Path.GetTempPath(),
        "kandoo-cwinb-diag-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void CrashReportStore_RedactsSecretsAcrossBearerJsonQueryAndUrlCredentials()
    {
        const string raw =
            "Failed GET https://admin:superSecretPass@192.168.1.10:5199/v1/stores?token=tok_abc123&api_key=faraz_999 " +
            "Authorization: Bearer eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.secret.sig " +
            "{\"session_token\":\"sess_secret_42\",\"device_token\":\"dev_secret_77\",\"api_key\":\"key_88\"}";

        var sanitized = CrashReportStore.RedactSecrets(raw);

        Assert.DoesNotContain("superSecretPass", sanitized, StringComparison.Ordinal);
        Assert.DoesNotContain("tok_abc123", sanitized, StringComparison.Ordinal);
        Assert.DoesNotContain("faraz_999", sanitized, StringComparison.Ordinal);
        Assert.DoesNotContain("eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9", sanitized, StringComparison.Ordinal);
        Assert.DoesNotContain("sess_secret_42", sanitized, StringComparison.Ordinal);
        Assert.DoesNotContain("dev_secret_77", sanitized, StringComparison.Ordinal);
        Assert.DoesNotContain("key_88", sanitized, StringComparison.Ordinal);
        Assert.Contains("Bearer [REDACTED]", sanitized, StringComparison.Ordinal);
        Assert.Contains("\"session_token\":\"[REDACTED]\"", sanitized, StringComparison.Ordinal);
        Assert.Contains("token=[REDACTED]", sanitized, StringComparison.Ordinal);
        Assert.Contains("https://[REDACTED]@192.168.1.10:5199", sanitized, StringComparison.Ordinal);
    }

    [Fact]
    public void CrashReportStore_WritesDailyDiagnosticLogsWithRedactionBundleAndFourteenDayRetention()
    {
        var dataDir = Path.Combine(_tempRoot, "data");
        var logsDir = Path.Combine(dataDir, "logs");
        var currentUtc = new DateTimeOffset(2026, 11, 29, 8, 30, 0, TimeSpan.Zero);
        var store = new CrashReportStore(
            dataDir,
            () => currentUtc,
            logsDirectory: logsDir);

        Directory.CreateDirectory(logsDir);
        for (var day = 1; day <= 18; day++)
        {
            var oldPath = Path.Combine(logsDir, $"kandoo-app-2026-10-{day:D2}.log");
            File.WriteAllText(oldPath, $"old-{day}", Encoding.UTF8);
        }

        var storeId = Guid.Parse("11111111-2222-3333-4444-555555555555");
        var diagReport = store.RecordDiagnostic(
            "ProductsPage",
            new HttpRequestException("Connection refused with Bearer topSecretSessionToken99"),
            hubBaseUrl: "http://192.168.1.50:5199?token=querySecret88",
            storeId: storeId,
            appVersion: "0.9.5 (52)");

        Assert.Contains("Kandoo diagnostic report", diagReport, StringComparison.Ordinal);
        Assert.Contains("Source: ProductsPage", diagReport, StringComparison.Ordinal);
        Assert.Contains($"StoreId: {storeId:D}", diagReport, StringComparison.Ordinal);
        Assert.Contains($"LogsDirectory: {logsDir}", diagReport, StringComparison.Ordinal);
        Assert.DoesNotContain("topSecretSessionToken99", diagReport, StringComparison.Ordinal);
        Assert.DoesNotContain("querySecret88", diagReport, StringComparison.Ordinal);

        var todayLogPath = store.GetDailyLogPath(currentUtc);
        Assert.True(File.Exists(todayLogPath));
        var logText = File.ReadAllText(todayLogPath, Encoding.UTF8);
        Assert.Contains("[DIAGNOSTIC]", logText, StringComparison.Ordinal);
        Assert.DoesNotContain("topSecretSessionToken99", logText, StringComparison.Ordinal);

        var retainedLogs = Directory.GetFiles(logsDir, "kandoo-app-*.log");
        Assert.Equal(CrashReportStore.MaxRetainedLogFiles, retainedLogs.Length);
        Assert.Contains(todayLogPath, retainedLogs);

        var bundleWithoutCrash = store.LoadDiagnosticBundle(
            appVersion: "0.9.5 (52)",
            hubBaseUrl: "http://192.168.1.50:5199",
            storeId: storeId);
        Assert.Contains("LastUnhandledCrash: none", bundleWithoutCrash, StringComparison.Ordinal);
        Assert.Contains("Recent Diagnostic Log Tail", bundleWithoutCrash, StringComparison.Ordinal);
        Assert.Contains("Source: ProductsPage", bundleWithoutCrash, StringComparison.Ordinal);

        store.Record("WinUI", new InvalidOperationException("Fatal failure Bearer crashSecret777"));
        var bundleWithCrash = store.LoadDiagnosticBundle(
            appVersion: "0.9.5 (52)",
            hubBaseUrl: "http://192.168.1.50:5199",
            storeId: storeId);
        Assert.Contains("Last Unhandled Crash", bundleWithCrash, StringComparison.Ordinal);
        Assert.DoesNotContain("crashSecret777", bundleWithCrash, StringComparison.Ordinal);
        Assert.Contains("Bearer [REDACTED]", bundleWithCrash, StringComparison.Ordinal);
    }

    [Fact]
    public void HubReturnsDataSource_MergesInstalledDataRootAndLegacyFallbackWithoutDuplicates()
    {
        var primaryDir = Path.Combine(_tempRoot, "installed-kandoo");
        var legacyDir = Path.Combine(_tempRoot, "legacy-localappdata");
        Directory.CreateDirectory(primaryDir);
        Directory.CreateDirectory(legacyDir);

        var storeId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
        var jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
        };

        var olderLegacyOnly = new ReturnEventRecord(
            EventId: "ret-legacy-1",
            StoreId: storeId,
            InvoiceNumber: "101",
            ProductId: "prod-1",
            ProductName: "کالای اول",
            ReturnQuantityMillis: 1_000,
            Reason: "برگشت قدیمی",
            RefundMethodCode: "CASH",
            RecordedAtUtc: new DateTimeOffset(2026, 11, 27, 10, 0, 0, TimeSpan.Zero),
            SyncedToHubReturnEndpoint: false,
            StockAdjustedInHub: true);

        var duplicateEvent = new ReturnEventRecord(
            EventId: "ret-shared-2",
            StoreId: storeId,
            InvoiceNumber: "102",
            ProductId: "prod-2",
            ProductName: "کالای دوم",
            ReturnQuantityMillis: 2_000,
            Reason: "برگشت مشترک",
            RefundMethodCode: "CARD",
            RecordedAtUtc: new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero),
            SyncedToHubReturnEndpoint: false,
            StockAdjustedInHub: true);

        var newestPrimary = new ReturnEventRecord(
            EventId: "ret-primary-3",
            StoreId: storeId,
            InvoiceNumber: "103",
            ProductId: "prod-3",
            ProductName: "کالای سوم",
            ReturnQuantityMillis: 3_000,
            Reason: "برگشت جدید",
            RefundMethodCode: "CREDIT_DEDUCTION",
            RecordedAtUtc: new DateTimeOffset(2026, 11, 29, 9, 0, 0, TimeSpan.Zero),
            SyncedToHubReturnEndpoint: true,
            StockAdjustedInHub: true);

        File.WriteAllLines(
            Path.Combine(legacyDir, HubReturnsDataSource.LedgerFileName),
            new[]
            {
                JsonSerializer.Serialize(olderLegacyOnly, jsonOptions),
                JsonSerializer.Serialize(duplicateEvent, jsonOptions),
                "{corrupt-trailing-line"
            },
            Encoding.UTF8);

        File.WriteAllLines(
            Path.Combine(primaryDir, HubReturnsDataSource.LedgerFileName),
            new[]
            {
                JsonSerializer.Serialize(duplicateEvent, jsonOptions),
                JsonSerializer.Serialize(newestPrimary, jsonOptions)
            },
            Encoding.UTF8);

        var primaryOnly = HubReturnsDataSource.ReadLocalRecords(primaryDir, storeId);
        Assert.Equal(2, primaryOnly.Count);

        var merged = HubReturnsDataSource.ReadLocalRecords(primaryDir, storeId, legacyFallbackFolder: legacyDir);
        Assert.Equal(3, merged.Count);
        Assert.Equal("103", merged[0].InvoiceNumber);
        Assert.Equal("102", merged[1].InvoiceNumber);
        Assert.Equal("101", merged[2].InvoiceNumber);
    }

    [Fact]
    public void StoreLocalSettingsStore_HydratesFromSetupWizardConfigurationWithoutOverwritingSavedOverrides()
    {
        var appDir = Path.Combine(_tempRoot, "setup-hydration");
        var customBackupDir = Path.Combine(_tempRoot, "wizard-backups");
        Directory.CreateDirectory(appDir);

        var setupStore = new SetupConfigurationStore(appDir);
        setupStore.Save(SetupConfiguration.Create(
            storeName: "فروشگاه کندوی مرکزی",
            managerName: "مریم رضایی",
            managerPhone: "۰۹۱۲۳۴۵۶۷۸۹",
            backupDirectory: customBackupDir,
            backupSchedule: "weekly"));

        var settingsStore = new StoreLocalSettingsStore(appDataDirectory: appDir);
        var hydrated = settingsStore.Load();

        Assert.Equal("فروشگاه کندوی مرکزی", hydrated.StoreName);
        Assert.Equal("مریم رضایی", hydrated.ManagerName);
        Assert.Equal("09123456789", hydrated.ManagerPhone);
        Assert.Equal(Path.GetFullPath(customBackupDir), hydrated.BackupDirectory);
        Assert.Equal("هفتگی + پشتیبان دوره‌ای هاب", hydrated.BackupSchedule);

        settingsStore.Save(hydrated with { StoreName = "فروشگاه کندوی ویرایش‌شده" });
        var afterOverride = settingsStore.Load();
        Assert.Equal("فروشگاه کندوی ویرایش‌شده", afterOverride.StoreName);
        Assert.Equal("مریم رضایی", afterOverride.ManagerName);
    }

    [Fact]
    public void AllCWinBPagesAndCrashViewer_WireRedactedDiagnosticsAndCleanPersianCopy()
    {
        var repoRoot = FindRepoRoot();
        var appDir = Path.Combine(repoRoot, "src", "Kandoo.App");

        var crashXaml = File.ReadAllText(Path.Combine(appDir, "CrashReportPage.xaml"), Encoding.UTF8);
        Assert.DoesNotContain("Germain", crashXaml, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("حفظه", crashXaml, StringComparison.Ordinal);
        Assert.Contains("گزارش تشخیصی و خطاهای برنامه", crashXaml, StringComparison.Ordinal);
        Assert.Contains("LogsDirectoryLabel", crashXaml, StringComparison.Ordinal);

        var settingsXaml = File.ReadAllText(Path.Combine(appDir, "SettingsPage.xaml"), Encoding.UTF8);
        Assert.Contains("پوشهٔ گزارش‌های خطا و تشخیصی", settingsXaml, StringComparison.Ordinal);
        Assert.Contains("مشاهدهٔ گزارش خطا", settingsXaml, StringComparison.Ordinal);

        string[] hubPages =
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

        foreach (var pageFile in hubPages)
        {
            var code = File.ReadAllText(Path.Combine(appDir, pageFile), Encoding.UTF8);
            Assert.Contains("AppCrashReports.RecordHandledError(", code, StringComparison.Ordinal);
            Assert.DoesNotContain("_lastError = exception.Message;", code, StringComparison.Ordinal);
        }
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

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }
}
