using System.Net;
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
    public void StorePageDiagnostics_RedactsSecretsAndPhonePiiAcrossBearerJsonQueryUrlAndPersianDigits()
    {
        const string raw =
            "Failed GET https://admin:superSecretPass@192.168.1.10:5199/v1/stores?token=tok_abc123&api_key=faraz_999 " +
            "Authorization: Bearer eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.secret.sig " +
            "customer=09123456789 manager=+989351112233 persian=۰۹۱۲۹۹۹۸۸۷۷ " +
            "{\"session_token\":\"sess_secret_42\",\"device_token\":\"dev_secret_77\",\"api_key\":\"key_88\"}";

        var sanitized = StorePageDiagnostics.RedactSecrets(raw);

        Assert.DoesNotContain("superSecretPass", sanitized, StringComparison.Ordinal);
        Assert.DoesNotContain("tok_abc123", sanitized, StringComparison.Ordinal);
        Assert.DoesNotContain("faraz_999", sanitized, StringComparison.Ordinal);
        Assert.DoesNotContain("eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9", sanitized, StringComparison.Ordinal);
        Assert.DoesNotContain("09123456789", sanitized, StringComparison.Ordinal);
        Assert.DoesNotContain("9351112233", sanitized, StringComparison.Ordinal);
        Assert.DoesNotContain("۰۹۱۲۹۹۹۸۸۷۷", sanitized, StringComparison.Ordinal);
        Assert.DoesNotContain("sess_secret_42", sanitized, StringComparison.Ordinal);
        Assert.DoesNotContain("dev_secret_77", sanitized, StringComparison.Ordinal);
        Assert.DoesNotContain("key_88", sanitized, StringComparison.Ordinal);
        Assert.Contains("Bearer [REDACTED]", sanitized, StringComparison.Ordinal);
        Assert.Contains("[REDACTED_PHONE]", sanitized, StringComparison.Ordinal);
        Assert.Contains("\"session_token\":\"[REDACTED]\"", sanitized, StringComparison.Ordinal);
        Assert.Contains("token=[REDACTED]", sanitized, StringComparison.Ordinal);
        Assert.Contains("https://[REDACTED]@192.168.1.10:5199", sanitized, StringComparison.Ordinal);
    }

    [Fact]
    public void StorePageDiagnostics_RedactsGroupedDashedParenthesizedAndBareNationalPhonesWithoutTouchingGuidsOrRials()
    {
        const string raw =
            "spaced=0912 345 6789 dashed=0912-345-6789 intl=+98 912 345 6789 parens=(0912) 345-6789 " +
            "intlParens=+98 (935) 111-2233 persianDashed=۰۹۱۲-۳۴۵-۶۷۸۹ bare=9123456789 bareSpaced=912 345 6789 " +
            "storeGuid=01234567-89ab-cdef-0912-345678901234 hexGuid=aaaaaaaa-bbbb-cccc-0912-3456789abcde " +
            "amountRial=9123456789 ریال amountToman=۹۱۲۳۴۵۶۷۸۹ تومان pair=9500 123456";

        var sanitized = StorePageDiagnostics.RedactSecrets(raw);

        Assert.DoesNotContain("0912 345 6789", sanitized, StringComparison.Ordinal);
        Assert.DoesNotContain("0912-345-6789", sanitized, StringComparison.Ordinal);
        Assert.DoesNotContain("+98 912 345 6789", sanitized, StringComparison.Ordinal);
        Assert.DoesNotContain("(0912) 345-6789", sanitized, StringComparison.Ordinal);
        Assert.DoesNotContain("111-2233", sanitized, StringComparison.Ordinal);
        Assert.DoesNotContain("۰۹۱۲-۳۴۵-۶۷۸۹", sanitized, StringComparison.Ordinal);
        Assert.Contains("spaced=[REDACTED_PHONE]", sanitized, StringComparison.Ordinal);
        Assert.Contains("dashed=[REDACTED_PHONE]", sanitized, StringComparison.Ordinal);
        Assert.Contains("intl=[REDACTED_PHONE]", sanitized, StringComparison.Ordinal);
        Assert.Contains("parens=[REDACTED_PHONE]", sanitized, StringComparison.Ordinal);
        Assert.Contains("intlParens=[REDACTED_PHONE]", sanitized, StringComparison.Ordinal);
        Assert.Contains("persianDashed=[REDACTED_PHONE]", sanitized, StringComparison.Ordinal);
        Assert.Contains("bare=[REDACTED_PHONE]", sanitized, StringComparison.Ordinal);
        Assert.Contains("bareSpaced=[REDACTED_PHONE]", sanitized, StringComparison.Ordinal);

        // Non-PII identifiers and currency amounts must remain intact for correlation and accounting diagnostics.
        Assert.Contains("storeGuid=01234567-89ab-cdef-0912-345678901234", sanitized, StringComparison.Ordinal);
        Assert.Contains("hexGuid=aaaaaaaa-bbbb-cccc-0912-3456789abcde", sanitized, StringComparison.Ordinal);
        Assert.Contains("amountRial=9123456789 ریال", sanitized, StringComparison.Ordinal);
        Assert.Contains("amountToman=۹۱۲۳۴۵۶۷۸۹ تومان", sanitized, StringComparison.Ordinal);
        Assert.Contains("pair=9500 123456", sanitized, StringComparison.Ordinal);
    }

    [Fact]
    public void StorePageDiagnostics_WritesDailyDiagnosticLogsWithRedactionBundleAndFourteenDayRetention()
    {
        var logsDir = Path.Combine(_tempRoot, "logs");
        var currentUtc = new DateTimeOffset(2026, 11, 29, 8, 30, 0, TimeSpan.Zero);
        var diagnostics = new StorePageDiagnostics(logsDir, () => currentUtc);

        Directory.CreateDirectory(logsDir);
        for (var day = 1; day <= 18; day++)
        {
            var oldPath = Path.Combine(logsDir, $"kandoo-ui-diagnostics-2026-10-{day:D2}.log");
            File.WriteAllText(oldPath, $"old-{day}", Encoding.UTF8);
        }

        var storeId = Guid.Parse("11111111-2222-3333-4444-555555555555");
        var diagReport = diagnostics.RecordDiagnostic(
            "ProductsPage",
            new HttpRequestException("Connection refused with Bearer topSecretSessionToken99"),
            hubBaseUrl: "http://192.168.1.50:5199?token=querySecret88",
            storeId: storeId,
            appVersion: "0.9.5 (59)");

        Assert.Contains("Kandoo diagnostic report", diagReport, StringComparison.Ordinal);
        Assert.Contains("Source: ProductsPage", diagReport, StringComparison.Ordinal);
        Assert.Contains($"StoreId: {storeId:D}", diagReport, StringComparison.Ordinal);
        Assert.Contains($"LogsDirectory: {logsDir}", diagReport, StringComparison.Ordinal);
        Assert.DoesNotContain("topSecretSessionToken99", diagReport, StringComparison.Ordinal);
        Assert.DoesNotContain("querySecret88", diagReport, StringComparison.Ordinal);

        var todayLogPath = diagnostics.GetDailyLogPath(currentUtc);
        Assert.True(File.Exists(todayLogPath));
        var logText = File.ReadAllText(todayLogPath, Encoding.UTF8);
        Assert.Contains("[DIAGNOSTIC]", logText, StringComparison.Ordinal);
        Assert.DoesNotContain("topSecretSessionToken99", logText, StringComparison.Ordinal);

        var retainedLogs = Directory.GetFiles(logsDir, "kandoo-ui-diagnostics-*.log");
        Assert.Equal(StorePageDiagnostics.MaxRetainedLogFiles, retainedLogs.Length);
        Assert.Contains(todayLogPath, retainedLogs);

        var bundleWithoutCrash = diagnostics.BuildSummaryBundle(
            lastUnhandledCrash: null,
            hubBaseUrl: "http://192.168.1.50:5199",
            storeId: storeId,
            appVersion: "0.9.5 (59)");
        Assert.Contains("LastUnhandledCrash: none", bundleWithoutCrash, StringComparison.Ordinal);
        Assert.Contains("Recent UI Diagnostic Log Tail", bundleWithoutCrash, StringComparison.Ordinal);
        Assert.Contains("Source: ProductsPage", bundleWithoutCrash, StringComparison.Ordinal);

        var bundleWithCrash = diagnostics.BuildSummaryBundle(
            lastUnhandledCrash: "Fatal failure Bearer crashSecret777",
            hubBaseUrl: "http://192.168.1.50:5199",
            storeId: storeId,
            appVersion: "0.9.5 (59)");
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
        Assert.Equal("09123456789", afterOverride.ManagerPhone);
    }

    [Fact]
    public void AllCWinBPages_WireStorePageDiagnosticsAndSettingsLogFolder()
    {
        var repoRoot = FindRepoRoot();
        var appDir = Path.Combine(repoRoot, "src", "Kandoo.App");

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
            Assert.Contains("StorePageDiagnostics.RecordPageError(", code, StringComparison.Ordinal);
            Assert.DoesNotContain("_lastError = exception.Message;", code, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task HubReturnsDataSource_WhenHubReturns404_PatchesStockWithoutOverwritingSpecificationAndHandlesNegativeLedger()
    {
        var ledgerDir = Path.Combine(_tempRoot, "return-ledger");
        Directory.CreateDirectory(ledgerDir);

        var storeId = Guid.Parse("22222222-3333-4444-5555-666666666666");
        var settings = new HubConnectionSettings("http://127.0.0.1:5199", storeId, "tok_test_session_12345678901234567890");
        string? capturedPatchBody = null;
        var patchCallCount = 0;

        using var handler = new StubHttpMessageHandler(async (request, cancellationToken) =>
        {
            var path = request.RequestUri?.AbsolutePath ?? string.Empty;
            if (request.Method == HttpMethod.Post && path.EndsWith("/returns", StringComparison.Ordinal))
            {
                return new HttpResponseMessage(HttpStatusCode.NotFound)
                {
                    Content = new StringContent("{\"code\":\"NOT_FOUND\"}", Encoding.UTF8, "application/json")
                };
            }

            if (request.Method == HttpMethod.Patch && path.Contains("/products/", StringComparison.Ordinal))
            {
                patchCallCount++;
                capturedPatchBody = request.Content is null
                    ? null
                    : await request.Content.ReadAsStringAsync(cancellationToken);

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        "{\"status\":\"SUCCEEDED\",\"response\":{\"version\":4,\"stock_millis\":7000}}",
                        Encoding.UTF8,
                        "application/json")
                };
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        using var httpClient = new HttpClient(handler);
        var source = new HubReturnsDataSource(httpClient, settings, ledgerDir);

        var outcome = await source.SubmitReturnAsync(new ReturnSubmissionInput(
            InvoiceNumber: "INV-501",
            ProductId: "holoo-1001",
            ProductName: "پیچ گوشتی صنعتی",
            ReturnQuantityMillis: 2_000,
            Reason: "بسته‌بندی مخدوش",
            RefundMethod: ReturnRefundMethod.Cash,
            CurrentProductStockMillis: 5_000,
            ProductBaseVersion: 3,
            OperationId: "op-return-501"));

        Assert.False(outcome.Event.SyncedToHubReturnEndpoint);
        Assert.True(outcome.Event.StockAdjustedInHub);
        Assert.Equal(1, patchCallCount);
        Assert.NotNull(capturedPatchBody);

        using (var patchDoc = JsonDocument.Parse(capturedPatchBody!))
        {
            Assert.Equal("op-return-501-stock", patchDoc.RootElement.GetProperty("operation_id").GetString());
            Assert.Equal(3L, patchDoc.RootElement.GetProperty("base_version").GetInt64());
            var payload = patchDoc.RootElement.GetProperty("payload");
            Assert.Equal(7_000L, payload.GetProperty("stock_millis").GetInt64());
            // Regression guard (Q-REVIEW-PR59-PR63): return stock adjustment must NEVER overwrite catalog specification.
            Assert.False(payload.TryGetProperty("specification", out _));
        }

        // Negative-stock guard: if currentStock + returnQuantity is still negative, do not crash with Hub HTTP 400;
        // record the return event durably in JSONL with StockAdjustedInHub = false.
        var negativeOutcome = await source.SubmitReturnAsync(new ReturnSubmissionInput(
            InvoiceNumber: "INV-502",
            ProductId: "holoo-1002",
            ProductName: "آچار فرانسه",
            ReturnQuantityMillis: 1_000,
            Reason: "تعویض سایز",
            RefundMethod: ReturnRefundMethod.CreditDeduction,
            CurrentProductStockMillis: -4_000,
            ProductBaseVersion: 2,
            OperationId: "op-return-502"));

        Assert.False(negativeOutcome.Event.StockAdjustedInHub);
        Assert.Equal(1, patchCallCount);
        Assert.Equal(2, source.ReadLocalRecords().Count);
    }

    [Fact]
    public void HubProductEditorDataSource_StripUnconfirmedStockSpecificationMarker_RemovesTokenWhilePreservingCatalogSpecs()
    {
        const string holooSpec = "UNCONFIRMED_STOCK | مدل GSB-13 | آلمان | واحد: عدد";
        Assert.True(HubProductEditorDataSource.HasUnconfirmedStockSpecificationMarker(holooSpec));
        Assert.Equal(
            "مدل GSB-13 | آلمان | واحد: عدد",
            HubProductEditorDataSource.StripUnconfirmedStockSpecificationMarker(holooSpec));

        Assert.True(HubProductEditorDataSource.HasUnconfirmedStockSpecificationMarker("UNCONFIRMED_STOCK"));
        Assert.Null(HubProductEditorDataSource.StripUnconfirmedStockSpecificationMarker("UNCONFIRMED_STOCK"));

        const string normalSpec = "ابعاد ۴۰×۶۰ سانتی‌متر";
        Assert.False(HubProductEditorDataSource.HasUnconfirmedStockSpecificationMarker(normalSpec));
        Assert.Equal(normalSpec, HubProductEditorDataSource.StripUnconfirmedStockSpecificationMarker(normalSpec));
    }

    [Fact]
    public void HubLocalBackupOperations_ValidatesSqliteHeaderCopiesAtomicallyAndCleansStaleWalOnRestore()
    {
        var dbDir = Path.Combine(_tempRoot, "hub-data");
        var backupDir = Path.Combine(_tempRoot, "backups");
        Directory.CreateDirectory(dbDir);
        Directory.CreateDirectory(backupDir);

        var liveDbPath = Path.Combine(dbDir, "hub.db");
        var liveWalPath = liveDbPath + "-wal";
        var liveShmPath = liveDbPath + "-shm";

        File.WriteAllBytes(liveDbPath, BuildValidSqlitePayload("live-db-v1"));
        File.WriteAllBytes(liveWalPath, Encoding.UTF8.GetBytes("active-wal-frames-v1"));
        File.WriteAllBytes(liveShmPath, Encoding.UTF8.GetBytes("shm-index"));

        var snapshotPath = Path.Combine(backupDir, "kandoo-hub-20261129T120000Z-aaaa.db");
        HubLocalBackupOperations.CreateSharedSnapshotCopy(liveDbPath, snapshotPath);
        Assert.True(File.Exists(snapshotPath));
        Assert.True(File.Exists(snapshotPath + "-wal"));

        // Corrupt/non-SQLite files must be rejected before touching live hub.db.
        var corruptBackupPath = Path.Combine(backupDir, "corrupt.db");
        File.WriteAllBytes(corruptBackupPath, Encoding.UTF8.GetBytes("not a sqlite file at all, even if padded past 100 bytes -----------------------------------------------------------------------"));
        Assert.Throws<InvalidDataException>(() =>
            HubLocalBackupOperations.RestoreValidatedBackupToDatabase(corruptBackupPath, liveDbPath));

        // Clean checkpointed backup (without -wal) must remove stale live -wal and -shm sidecars on restore.
        var cleanBackupPath = Path.Combine(backupDir, "kandoo-hub-20261128T230000Z-bbbb.db");
        var cleanPayload = BuildValidSqlitePayload("restored-clean-checkpointed-db");
        File.WriteAllBytes(cleanBackupPath, cleanPayload);

        HubLocalBackupOperations.RestoreValidatedBackupToDatabase(cleanBackupPath, liveDbPath);
        Assert.Equal(cleanPayload, File.ReadAllBytes(liveDbPath));
        Assert.False(File.Exists(liveWalPath));
        Assert.False(File.Exists(liveShmPath));
    }

    [Fact]
    public async Task HubProductDataSource_CapsPerRequestLimitAt100AndFollowsNextCursorAcrossPages()
    {
        var storeId = Guid.Parse("77777777-8888-9999-aaaa-bbbbbbbbbbbb");
        var settings = new HubConnectionSettings("http://127.0.0.1:5199", storeId, "tok_products_page_1234567890123456");
        var seenUrls = new List<string>();

        using var handler = new StubHttpMessageHandler((request, _) =>
        {
            var uri = request.RequestUri!;
            seenUrls.Add(uri.PathAndQuery);
            var query = uri.Query;

            // Mirror HubProductCatalogService.List: any limit > 100 is rejected with HTTP 400.
            var limitMatch = System.Text.RegularExpressions.Regex.Match(query, @"(?:[?&])limit=(\d+)");
            if (limitMatch.Success)
            {
                var parsedLimit = int.Parse(limitMatch.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
                if (parsedLimit is < 1 or > 100)
                {
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest)
                    {
                        Content = new StringContent("{\"code\":\"VALIDATION_ERROR\"}", Encoding.UTF8, "application/json")
                    });
                }
            }

            string payload;
            if (!query.Contains("cursor=", StringComparison.Ordinal))
            {
                payload = BuildProductPageJson(startIndex: 1, count: 100, nextCursor: "cur-page-2");
            }
            else if (query.Contains("cursor=cur-page-2", StringComparison.Ordinal))
            {
                payload = BuildProductPageJson(startIndex: 101, count: 100, nextCursor: "cur-page-3");
            }
            else
            {
                payload = BuildProductPageJson(startIndex: 201, count: 30, nextCursor: null);
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            });
        });

        using var httpClient = new HttpClient(handler);
        var source = new HubProductDataSource(httpClient, settings);

        // 1. Existing callers passing limit: 200 (e.g. AndroidStoreProductsPage) succeed via two 100-item pages.
        var twoHundred = await source.LoadProductsAsync(groupId: null, query: null, limit: 200);
        Assert.Equal(200, twoHundred.Count);
        Assert.Equal("p-1", twoHundred[0].ProductId);
        Assert.Equal("p-200", twoHundred[199].ProductId);
        Assert.Equal(2, seenUrls.Count);
        Assert.All(seenUrls, u => Assert.Contains("limit=100", u, StringComparison.Ordinal));

        // 2. LoadAllProductsAsync traverses all cursor pages and returns all 230 catalog items.
        seenUrls.Clear();
        var all = await source.LoadAllProductsAsync();
        Assert.Equal(230, all.Count);
        Assert.Equal("p-230", all[229].ProductId);
        Assert.Equal(3, seenUrls.Count);
    }

    [Fact]
    public void HubAccountingDataSource_SummarizeStockByGroup_ResolvesGroupNamesAndHandlesLargeValuesWithoutInt64Overflow()
    {
        var groupMap = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["grp-power-tools"] = "ابزار برقی"
        };

        var products = new[]
        {
            new ProductRow(
                ProductId: "p-1",
                Name: "کابل صنعتی سنگین",
                GroupId: "grp-power-tools",
                UnitPriceRials: 1_200_000_000L,
                IsActive: true,
                StockMillis: 20_000_000L, // 20,000 units * 1,000,000,000 Rials -> 20,000,000,000,000 Rials (intermediate product > Int64.MaxValue!)
                PurchasePriceRials: 1_000_000_000L),
            new ProductRow(
                ProductId: "p-2",
                Name: "پیچ متفرقه",
                GroupId: "grp-orphan-technical-id",
                UnitPriceRials: 50_000L,
                IsActive: true,
                StockMillis: 2_000L,
                PurchasePriceRials: 30_000L)
        };

        var groups = HubAccountingDataSource.SummarizeStockByGroup(products, groupMap);

        Assert.Equal(2, groups.Count);
        Assert.Equal("ابزار برقی", groups[0].GroupName);
        Assert.Equal(20_000_000_000_000L, groups[0].TotalValueRials);
        Assert.Equal("بدون گروه", groups[1].GroupName);
        Assert.Equal(60_000L, groups[1].TotalValueRials);
    }

    [Fact]
    public void CustomerAndProductFilters_MatchE164PhonesLocalZeroNineQueriesZwnjCompoundsAndGroupNames()
    {
        var customers = new[]
        {
            new CustomerRow("c-1", "محمد\u200cرضا کریمی", "+989123456789", 2_500_000, 0),
            new CustomerRow("c-2", "سارا حسینی", "+989351112233", 1_000_000, 200_000)
        };

        // Local 09..., Persian spaced digits, and ZWNJ/space customer name queries all match E.164 Hub rows.
        Assert.Single(CustomerDirectoryFilter.Apply(customers, "09123456789"));
        Assert.Single(CustomerDirectoryFilter.Apply(customers, "۰۹۱۲ ۳۴۵"));
        Assert.Single(CustomerDirectoryFilter.Apply(customers, "0912-345-6789"));
        Assert.Single(CustomerDirectoryFilter.Apply(customers, "محمد رضا"));

        var groups = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["grp-hand-tools"] = "ابزار دستی"
        };
        var products = new[]
        {
            new ProductRow("p-1", "پیچ\u200cگوشتی چهارسو", "grp-hand-tools", 180_000, true, ProductTagNumber: 42),
            new ProductRow("p-2", "شیرآلات اهرمی", null, 950_000, true, ProductTagNumber: 43)
        };

        Assert.Single(ProductCatalogFilter.Apply(products, ProductListFilter.All, "پیچ گوشتی", groups));
        Assert.Single(ProductCatalogFilter.Apply(products, ProductListFilter.All, "شیر آلات", groups));
        Assert.Single(ProductCatalogFilter.Apply(products, ProductListFilter.All, "ابزار دستی", groups));
    }

    private static string BuildProductPageJson(int startIndex, int count, string? nextCursor)
    {
        var items = Enumerable.Range(startIndex, count)
            .Select(i => new
            {
                product_id = $"p-{i}",
                name = $"کالا {i}",
                unit_price_rials = 100_000L,
                is_active = true,
                version = 1L,
                stock_millis = 1_000L
            })
            .ToArray();

        return JsonSerializer.Serialize(new
        {
            status = "OK",
            items,
            total_count = 230,
            next_cursor = nextCursor
        });
    }

    private static byte[] BuildValidSqlitePayload(string marker)
    {
        var payload = new byte[256];
        var header = Encoding.ASCII.GetBytes("SQLite format 3\0");
        Buffer.BlockCopy(header, 0, payload, 0, header.Length);
        var markerBytes = Encoding.UTF8.GetBytes(marker);
        Buffer.BlockCopy(markerBytes, 0, payload, 100, Math.Min(markerBytes.Length, payload.Length - 100));
        return payload;
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _responder;

        public StubHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
        {
            _responder = responder;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            _responder(request, cancellationToken);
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
