using System.Net;
using System.Text;
using System.Text.Json;
using Kandoo.Core;
using Xunit;

namespace Kandoo.App.Tests;

public sealed class CWinBUiFidelityBoardAuditTests
{
    private static readonly HubConnectionSettings TestSettings = new(
        "https://127.0.0.1:8443",
        Guid.Parse("44444444-5555-6666-7777-888888888888"),
        "tok_owner_session_fidelity");

    [Fact]
    public async Task ReplicationChip_MapsAllStatesAndHandles404AndFailurePaths()
    {
        using var syncedDoc = JsonDocument.Parse("""
            {
              "status": "OK",
              "chip": "SYNCED",
              "outbox_depth": 0,
              "consecutive_failures": 0,
              "writer_fenced": false,
              "last_success_at_utc": "2026-11-29T06:00:00Z",
              "last_status": "ACCEPTED"
            }
            """);
        var synced = ReplicationMapper.Map(syncedDoc.RootElement);
        Assert.Equal("همگام با ابر", synced.ChipBadgeText);
        Assert.Equal("#256B43", synced.ChipBadgeHex);
        Assert.Contains("صف خالی", synced.QueueDetailDisplay, StringComparison.Ordinal);

        using var pendingDoc = JsonDocument.Parse("""
            {
              "status": "OK",
              "chip": "PENDING",
              "outbox_depth": 7,
              "consecutive_failures": 0,
              "writer_fenced": false
            }
            """);
        var pending = ReplicationMapper.Map(pendingDoc.RootElement);
        Assert.Equal("در صف ارسال (7)", pending.ChipBadgeText);
        Assert.Equal("#6B5A3E", pending.ChipBadgeHex);
        Assert.Contains("7 رویداد منتظر ارسال", pending.QueueDetailDisplay, StringComparison.Ordinal);

        using var offlineDoc = JsonDocument.Parse("""
            {
              "status": "OK",
              "chip": "OFFLINE",
              "outbox_depth": 12,
              "consecutive_failures": 3,
              "writer_fenced": false,
              "last_reason": "CLOUD_UNREACHABLE",
              "next_attempt_at_utc": "2026-11-29T06:15:00Z"
            }
            """);
        var offline = ReplicationMapper.Map(offlineDoc.RootElement);
        Assert.Equal("آفلاین · در صف (12)", offline.ChipBadgeText);
        Assert.Equal("#9A3B0A", offline.ChipBadgeHex);
        Assert.Contains("12 رویداد در صف", offline.QueueDetailDisplay, StringComparison.Ordinal);
        Assert.Contains("CLOUD_UNREACHABLE", offline.QueueDetailDisplay, StringComparison.Ordinal);

        using var fencedDoc = JsonDocument.Parse("""
            {
              "status": "OK",
              "chip": "IDLE",
              "outbox_depth": 2,
              "writer_fenced": true
            }
            """);
        var fenced = ReplicationMapper.Map(fencedDoc.RootElement);
        Assert.Equal("قفل نوشتن فعال", fenced.ChipBadgeText);
        Assert.Equal("#9A3B0A", fenced.ChipBadgeHex);

        using var neverRunDoc = JsonDocument.Parse("""
            {
              "status": "OK",
              "chip": "NEVER_RUN",
              "outbox_depth": 0
            }
            """);
        var neverRun = ReplicationMapper.Map(neverRunDoc.RootElement);
        Assert.Equal("محلی (اجرانشده)", neverRun.ChipBadgeText);
        Assert.Equal("#5A4630", neverRun.ChipBadgeHex);

        // Failure-path validation on malformed JSON payloads
        using var badArrayDoc = JsonDocument.Parse("[]");
        Assert.Throws<JsonException>(() => ReplicationMapper.Map(badArrayDoc.RootElement));

        using var negDepthDoc = JsonDocument.Parse("""{"status":"OK","chip":"PENDING","outbox_depth":-1}""");
        Assert.Throws<JsonException>(() => ReplicationMapper.Map(negDepthDoc.RootElement));

        using var badBoolDoc = JsonDocument.Parse("""{"status":"OK","chip":"IDLE","writer_fenced":"yes"}""");
        Assert.Throws<JsonException>(() => ReplicationMapper.Map(badBoolDoc.RootElement));

        // 404 compatibility on older Hub + 500 error propagation
        var notFoundSource = new HubStatusDataSource(
            new HttpClient(new StubHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)))),
            TestSettings);
        Assert.Null(await notFoundSource.TryGetReplicationAsync());

        var errorSource = new HubStatusDataSource(
            new HttpClient(new StubHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)))),
            TestSettings);
        await Assert.ThrowsAsync<InvalidOperationException>(() => errorSource.TryGetReplicationAsync());
    }

    [Fact]
    public void SettingsDataPaths_AlignsWithKandooDataPathsAndFindsInstalledHubDb()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"kandoo-cwinb-paths-{Guid.NewGuid():N}");
        var fakeLocalAppData = Path.Combine(tempRoot, "LocalAppData");
        var fakeInstallDir = Path.Combine(tempRoot, "ProgramFiles", "Kandoo");
        var ownerChosenDataDir = Path.Combine(tempRoot, "OwnerData");
        Directory.CreateDirectory(fakeLocalAppData);
        Directory.CreateDirectory(fakeInstallDir);
        Directory.CreateDirectory(ownerChosenDataDir);

        try
        {
            // Default resolves to <LocalAppData>/Kandoo per Decision 64
            var defaultResolved = StoreLocalSettingsStore.ResolveInstalledDataRoot(
                configuredDataDirectory: null,
                localApplicationData: fakeLocalAppData,
                installDirectory: fakeInstallDir);
            Assert.Equal(
                Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.Combine(fakeLocalAppData, "Kandoo"))),
                defaultResolved);

            // Containment guard: refusing data directory inside install directory falls back safely
            var insideInstall = Path.Combine(fakeInstallDir, "userdata");
            var guardedResolved = StoreLocalSettingsStore.ResolveInstalledDataRoot(
                configuredDataDirectory: insideInstall,
                localApplicationData: fakeLocalAppData,
                installDirectory: fakeInstallDir);
            Assert.Equal(defaultResolved, guardedResolved);

            // Owner-chosen folder outside install directory is honored
            var customResolved = StoreLocalSettingsStore.ResolveInstalledDataRoot(
                configuredDataDirectory: ownerChosenDataDir,
                localApplicationData: fakeLocalAppData,
                installDirectory: fakeInstallDir);
            Assert.Equal(
                Path.TrimEndingDirectorySeparator(Path.GetFullPath(ownerChosenDataDir)),
                customResolved);

            // Database lookup order: absent -> null, default Kandoo/hub.db -> found, ownerChosen/hub.db -> preferred
            Assert.Null(StoreLocalSettingsStore.FindHubDatabasePath(
                configuredDataDirectory: ownerChosenDataDir,
                localApplicationData: fakeLocalAppData,
                appBaseDirectory: fakeInstallDir));

            var defaultKandooDir = Path.Combine(fakeLocalAppData, "Kandoo");
            Directory.CreateDirectory(defaultKandooDir);
            var defaultHubDb = Path.Combine(defaultKandooDir, "hub.db");
            File.WriteAllBytes(defaultHubDb, new byte[] { 1, 2, 3 });
            Assert.Equal(
                defaultHubDb,
                StoreLocalSettingsStore.FindHubDatabasePath(
                    configuredDataDirectory: ownerChosenDataDir,
                    localApplicationData: fakeLocalAppData,
                    appBaseDirectory: fakeInstallDir));

            var ownerHubDb = Path.Combine(ownerChosenDataDir, "hub.db");
            File.WriteAllBytes(ownerHubDb, new byte[] { 4, 5, 6 });
            Assert.Equal(
                ownerHubDb,
                StoreLocalSettingsStore.FindHubDatabasePath(
                    configuredDataDirectory: ownerChosenDataDir,
                    localApplicationData: fakeLocalAppData,
                    appBaseDirectory: fakeInstallDir));

            // StoreLocalSettingsStore with explicit defaultDataRoot points backups/captures to ownerChosenDataDir
            var settingsDir = Path.Combine(tempRoot, "SettingsJson");
            var storeWithCustomDataRoot = new StoreLocalSettingsStore(
                appDataDirectory: settingsDir,
                defaultDataRoot: ownerChosenDataDir);
            var defaults = storeWithCustomDataRoot.Load();
            Assert.Equal(Path.Combine(ownerChosenDataDir, "backups"), defaults.BackupDirectory);
            Assert.Equal(Path.Combine(ownerChosenDataDir, "captures"), defaults.CaptureDirectory);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }

    [Fact]
    public async Task ProductStockCount_ClearsHolooUnconfirmedMarkerWhilePreservingCustomFields()
    {
        var initialFields = new[]
        {
            new ProductOperatorField("جنس", "لاتکس"),
            new ProductOperatorField("stock_status", "unconfirmed"),
            new ProductOperatorField("بسته‌بندی", "۱۰ عددی")
        };

        Assert.True(HubProductEditorDataSource.HasUnconfirmedStockMarker(initialFields));

        var editableOnly = HubProductEditorDataSource.FilterEditableOperatorFields(initialFields);
        Assert.Equal(2, editableOnly.Count);
        Assert.Equal("جنس", editableOnly[0].Key);
        Assert.Equal("بسته‌بندی", editableOnly[1].Key);

        // Metadata-only save preserves unconfirmed marker until warehouse count
        var metadataSaveFields = HubProductEditorDataSource.MergeSavedOperatorFields(
            editableOnly,
            preserveUnconfirmedStockMarker: true);
        Assert.Equal(3, metadataSaveFields.Count);
        Assert.True(HubProductEditorDataSource.HasUnconfirmedStockMarker(metadataSaveFields));

        // Physical stock adjustment strips stock_status=unconfirmed on PATCH wire payload
        string? capturedPatchBody = null;
        var handler = new StubHandler(async request =>
        {
            capturedPatchBody = await request.Content!.ReadAsStringAsync();
            return JsonResponse(HttpStatusCode.OK, """
                {
                  "status": "SUCCEEDED",
                  "response": {
                    "version": 2,
                    "stock_millis": 15000,
                    "product": { "product_id": "prod-holoo-1", "version": 2 }
                  }
                }
                """);
        });

        var confirmedFields = HubProductEditorDataSource.StripUnconfirmedStockMarker(initialFields);
        Assert.False(HubProductEditorDataSource.HasUnconfirmedStockMarker(confirmedFields));

        var editor = new HubProductEditorDataSource(new HttpClient(handler), TestSettings);
        var updated = await editor.UpdateProductDetailedAsync(new ProductEditorUpdateRequest(
            ProductId: "prod-holoo-1",
            BaseVersion: 1,
            StockMillis: 15_000,
            OperatorFields: confirmedFields,
            Specification: "آخرین تعدیل موجودی (+15): شمارش انبار",
            IncludeSpecification: true));

        Assert.Equal(2, updated.Version);
        Assert.Equal(15_000, updated.StockMillis);
        Assert.NotNull(capturedPatchBody);
        using var patchDoc = JsonDocument.Parse(capturedPatchBody!);
        var patchPayload = patchDoc.RootElement.GetProperty("payload");
        var sentFields = patchPayload.GetProperty("operator_fields");
        Assert.Equal(2, sentFields.GetArrayLength());
        Assert.Equal("جنس", sentFields[0].GetProperty("key").GetString());
        Assert.Equal("لاتکس", sentFields[0].GetProperty("value").GetString());
        Assert.Equal("بسته‌بندی", sentFields[1].GetProperty("key").GetString());
        Assert.Equal("۱۰ عددی", sentFields[1].GetProperty("value").GetString());

        // Verify ProductMapper now treats the counted item as ReadyForSale (#256B43)
        using var mappedDoc = JsonDocument.Parse("""
            {
              "items": [
                {
                  "product_id": "prod-holoo-1",
                  "name": "بادکنک کرومی",
                  "unit_price_rials": 250000,
                  "is_active": true,
                  "stock_millis": 15000,
                  "specification": "آخرین تعدیل موجودی (+15): شمارش انبار",
                  "operator_fields": [
                    { "key": "جنس", "value": "لاتکس" },
                    { "key": "بسته‌بندی", "value": "۱۰ عددی" }
                  ]
                }
              ]
            }
            """);
        var mapped = ProductMapper.Map(mappedDoc.RootElement);
        Assert.Single(mapped);
        Assert.False(mapped[0].StockUnconfirmed);
        Assert.Equal("آماده فروش", mapped[0].StatusBadgeText);
        Assert.Equal("#256B43", mapped[0].StatusBadgeHex);
    }

    [Fact]
    public void ProductVariantSubtitle_ResolvesHumanGroupNamesAndHidesTechnicalIds()
    {
        var guidRow = new ProductRow(
            ProductId: "p-1",
            Name: "بادکنک",
            GroupId: "a1b2c3d4-e5f6-4789-abcd-0123456789ab",
            UnitPriceRials: 100_000,
            IsActive: true,
            Type: "کرومی",
            Color: "سبز");

        // Without dictionary, technical UUID is suppressed
        Assert.Equal("کرومی · سبز", guidRow.VariantSubtitle);

        // With dictionary, human group path is shown
        var groupMap = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["a1b2c3d4-e5f6-4789-abcd-0123456789ab"] = "تزئینات تولد/بادکنک"
        };
        Assert.Equal("کرومی · سبز · تزئینات تولد/بادکنک", guidRow.FormatVariantSubtitle(groupMap));

        // grp-* technical ID is also suppressed when unresolved
        var grpRow = guidRow with { GroupId = "grp-9876543210abcdef" };
        Assert.Equal("کرومی · سبز", grpRow.VariantSubtitle);

        // Human group string still displays even without dictionary
        var namedRow = guidRow with { GroupId = "کادویی" };
        Assert.Equal("کرومی · سبز · کادویی", namedRow.VariantSubtitle);
    }

    [Fact]
    public void AllThirteenCWinBBoards_MatchXamlHeadingsColumnsTokensAndRunLocalSteps()
    {
        var repoRoot = LocateRepositoryRoot();
        var designDir = Path.Combine(repoRoot, "docs", "design");
        var appDir = Path.Combine(repoRoot, "src", "Kandoo.App");

        string[] thirteenBoards =
        {
            "Products.dc.html",
            "Product.dc.html",
            "Product-Edit.dc.html",
            "Customers.dc.html",
            "Return.dc.html",
            "Receivables.dc.html",
            "Settings.dc.html",
            "Devices.dc.html",
            "Accounting.dc.html",
            "Sales-Report.dc.html",
            "Inventory-Value.dc.html",
            "Pro-View.dc.html",
            "States.dc.html"
        };
        foreach (var board in thirteenBoards)
        {
            var boardPath = Path.Combine(designDir, board);
            Assert.True(File.Exists(boardPath), $"Expected C-WIN-B board file missing: {board}");
            var boardHtml = File.ReadAllText(boardPath);
            Assert.Contains("dir=\"rtl\"", boardHtml, StringComparison.Ordinal);
        }

        // Verify ProductsPage.xaml vs Products.dc.html
        var productsXaml = File.ReadAllText(Path.Combine(appDir, "ProductsPage.xaml"));
        foreach (var expected in new[]
                 {
                     "کالاها", "کالای جدید", "دریافت اطلاعات از نرم‌افزار دیگر", "جست‌وجو: نام، کد رقمی یا بارکد",
                     "همه", "قیمت ناقص", "موجودی تأییدنشده", "موجودی کم", "مدیریت گروه‌ها",
                     "کد رقمی", "نام", "بارکد", "قیمت", "موجودی", "وضعیت",
                     "کالای «قیمت ناقص» تا ثبت قیمت قابل فروش نیست."
                 })
        {
            Assert.Contains(expected, productsXaml, StringComparison.Ordinal);
        }

        // Verify ProductEditorPage.xaml vs Product.dc.html + Product-Edit.dc.html + Tab order
        var editorXaml = File.ReadAllText(Path.Combine(appDir, "ProductEditorPage.xaml"));
        foreach (var expected in new[]
                 {
                     "ثبت کالای جدید", "نام کالا", "نوع کالا", "رنگ", "قیمت", "قیمت خرید",
                     // M-028 §4 supersedes the board: the old «کد قدیمی» row is «بارکد» now, the reason
                     // is optional, and the search also matches the barcode.
                     "تگ رقمی", "تعداد در انبار", "بارکد", "گروه / زیرگروه", "ثبت کالا",
                     "اگر نام، قیمت یا تعداد خالی باشد، کالا ساخته نمی‌شود و خطا نشان داده می‌شود.",
                     "تغییر موجودی", "تعداد (مثبت یا منفی)", "دلیل (اختیاری)", "ثبت تغییر",
                     "تغییر موجودی یک رویداد جدید ثبت می‌کند و گذشته را پاک نمی‌کند.", "ذخیره",
                     "فیلدهای دلخواه فروشگاه", "ReturnType=\"Next\""
                 })
        {
            Assert.Contains(expected, editorXaml, StringComparison.Ordinal);
        }

        // Verify CustomersPage.xaml, ReceivablesPage.xaml, ReturnsPage.xaml
        var customersXaml = File.ReadAllText(Path.Combine(appDir, "CustomersPage.xaml"));
        foreach (var expected in new[] { "مشتری‌ها", "جست‌وجو: نام یا شماره", "جمع خرید", "طلب", "آخرین فاکتورها" })
        {
            Assert.Contains(expected, customersXaml, StringComparison.Ordinal);
        }

        var receivablesXaml = File.ReadAllText(Path.Combine(appDir, "ReceivablesPage.xaml"));
        foreach (var expected in new[] { "طلب از مشتری‌ها", "جمع طلب", "مشتری", "موبایل", "قدیمی‌ترین فاکتور", "عملیات" })
        {
            Assert.Contains(expected, receivablesXaml, StringComparison.Ordinal);
        }

        var returnsXaml = File.ReadAllText(Path.Combine(appDir, "ReturnsPage.xaml"));
        foreach (var expected in new[]
                 {
                     "برگشت یا لغو فاکتور", "شماره‌ی فاکتور", "کالاهای برگشتی",
                     "تعداد برگشتی", "دلیل (الزامی)", "بازپرداخت", "نقدی", "کارت", "کسر از طلب", "ثبت برگشت"
                 })
        {
            Assert.Contains(expected, returnsXaml, StringComparison.Ordinal);
        }

        // Verify SettingsPage.xaml & DevicesPage.xaml (including Sync Chip + manual zero-tracking update link)
        // M-024 §1 (PO 2026-12-05): Settings = Backup + Printing (printer name only, card «چاپگر»)
        // + Hub status; the SMS panel and the capture UI are removed from the store UI.
        var settingsXaml = File.ReadAllText(Path.Combine(appDir, "SettingsPage.xaml"));
        foreach (var expected in new[]
                 {
                     // M-027 §3 (PM 2026-12-06): store-facing Settings says «سرویس کندو», keeps one
                     // line each for service status / last sync / last backup / disk space plus a
                     // copy-report button; version, cloud queue and log folder moved behind the dev flag.
                     "تنظیمات", "وضعیت سرویس کندو", "وضعیت سرویس", "کپی گزارش",
                     "نسخه", "آخرین هماهنگی", "آخرین پشتیبان‌گیری", "فضای خالی دیسک",
                     "صف همگام‌سازی ابر", "دریافت نسخهٔ جدید (بدون ردیابی)", "مشخصات فروشگاه",
                     "پیامک", "پشتیبان‌گیری", "پشتیبان‌گیری الان", "بازیابی از پشتیبان",
                     "چاپگر"
                 })
        {
            Assert.Contains(expected, settingsXaml, StringComparison.Ordinal);
        }

        var devicesXaml = File.ReadAllText(Path.Combine(appDir, "DevicesPage.xaml"));
        foreach (var expected in new[]
                 {
                     "دستگاه‌ها و دسترسی", "افزودن گوشی", "سطح دسترسی",
                     "فروشنده: فقط فاکتور", "اپراتور: فاکتور و تعریف کالا", "مدیر: همه‌چیز",
                     "ساخت کد جفت‌سازی", "دستگاه‌های متصل"
                 })
        {
            Assert.Contains(expected, devicesXaml, StringComparison.Ordinal);
        }

        // Verify AccountingPage.xaml vs Accounting / Sales-Report / Inventory-Value / Pro-View boards
        var accountingXaml = File.ReadAllText(Path.Combine(appDir, "AccountingPage.xaml"));
        foreach (var expected in new[]
                 {
                     "حسابداری", "نمای حرفه‌ای (برای حسابدار)", "امروز", "این هفته", "این ماه", "بازه‌ی دلخواه",
                     "کارت‌خوان", "کارت‌به‌کارت", "نقدی", "ثبت قیمت خرید", "این عدد از کجا آمده؟ (دیدن فاکتورها)",
                     "نمای حرفه‌ای روشن است", "سند", "تاریخ", "شرح", "بدهکار", "بستانکار", "منبع", "سند دستی جدید",
                     "فروش کل", "تعداد فاکتور", "میانگین هر فاکتور", "پرفروش‌ترین کالاها",
                     "ارزش کل موجودی", "کالاهای بدون قیمت خرید"
                 })
        {
            Assert.Contains(expected, accountingXaml, StringComparison.Ordinal);
        }

        // Verify StatesPage.xaml + App.xaml.cs Windows right-side chrome + 8s LAN HttpClient across C-WIN-B pages
        var statesXaml = File.ReadAllText(Path.Combine(appDir, "StatesPage.xaml"));
        foreach (var expected in new[] { "حالت‌های خالی و خطا", "همه‌چیز بررسی شده است", "ارتباط با سرویس کندو برقرار نشد", "خطای غیرمنتظره" })
        {
            Assert.Contains(expected, statesXaml, StringComparison.Ordinal);
        }

        var appCs = File.ReadAllText(Path.Combine(appDir, "App.xaml.cs"));
        Assert.Contains("window.FlowDirection = FlowDirection.LeftToRight", appCs, StringComparison.Ordinal);

        string[] hubBackedPages =
        {
            "ProductsPage.xaml.cs",
            "ProductEditorPage.xaml.cs",
            "CustomersPage.xaml.cs",
            "ReceivablesPage.xaml.cs",
            "ReturnsPage.xaml.cs",
            "SettingsPage.xaml.cs",
            "DevicesPage.xaml.cs",
            "AccountingPage.xaml.cs"
        };
        foreach (var csFile in hubBackedPages)
        {
            var code = File.ReadAllText(Path.Combine(appDir, csFile));
            Assert.Contains("StoreSidebarHelper.CreateHubHttpClient()", code, StringComparison.Ordinal);
        }

        // Verify no forbidden terms ("رسید" standalone / "فاکتور رسمی") or <RoundRectangle in C-WIN-B XAML
        string[] cwinbXamlFiles =
        {
            "ProductsPage.xaml", "ProductEditorPage.xaml", "CustomersPage.xaml",
            "ReceivablesPage.xaml", "ReturnsPage.xaml", "SettingsPage.xaml",
            "DevicesPage.xaml", "AccountingPage.xaml", "StatesPage.xaml"
        };
        foreach (var xamlName in cwinbXamlFiles)
        {
            var xaml = File.ReadAllText(Path.Combine(appDir, xamlName));
            Assert.DoesNotContain("<RoundRectangle", xaml, StringComparison.Ordinal);
            Assert.DoesNotContain("فاکتور رسمی", xaml, StringComparison.Ordinal);
        }

        // Verify RUN-LOCAL.md Step 3 matches actual C-WIN-B product creation UI labels
        var runLocal = File.ReadAllText(Path.Combine(repoRoot, "RUN-LOCAL.md"));
        Assert.Contains("«کالاها»", runLocal, StringComparison.Ordinal);
        Assert.Contains("«کالای جدید»", runLocal, StringComparison.Ordinal);
        Assert.Contains("«ثبت کالا»", runLocal, StringComparison.Ordinal);
        Assert.Contains("تعداد در انبار", runLocal, StringComparison.Ordinal);
    }

    private static string LocateRepositoryRoot()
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

    private static HttpResponseMessage JsonResponse(HttpStatusCode code, string json) =>
        new(code)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    private sealed class StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) => responder(request);
    }
}
