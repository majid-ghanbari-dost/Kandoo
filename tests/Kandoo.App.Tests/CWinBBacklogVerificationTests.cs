using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Kandoo.Core;
using Xunit;

namespace Kandoo.App.Tests;

public sealed class CWinBBacklogVerificationTests
{
    private static readonly HubConnectionSettings TestSettings = new(
        "https://127.0.0.1:8443",
        Guid.Parse("33333333-4444-5555-6666-777777777777"),
        "tok_owner_session_cwinb");

    [Fact]
    public async Task ProductGroupsCascade_FiltersRootAndSubgroupsAndCreatesHierarchy()
    {
        string? postGroupBody = null;
        var handler = new StubHandler(async request =>
        {
            if (request.Method == HttpMethod.Post &&
                request.RequestUri!.AbsolutePath.EndsWith("/product-groups", StringComparison.Ordinal))
            {
                postGroupBody = await request.Content!.ReadAsStringAsync();
                return JsonResponse(HttpStatusCode.Created, """{"status":"CREATED"}""");
            }

            return JsonResponse(HttpStatusCode.OK, """
                {
                  "status": "OK",
                  "groups": [
                    { "group_id": "g-party", "parent_group_id": null, "name": "تزئینات تولد", "is_active": true },
                    { "group_id": "g-balloon", "parent_group_id": "g-party", "name": "بادکنک لاتکس", "is_active": true },
                    { "group_id": "g-candle", "parent_group_id": "g-party", "name": "شمع", "is_active": true },
                    { "group_id": "g-gift", "parent_group_id": null, "name": "کادویی", "is_active": true }
                  ]
                }
                """);
        });

        var source = new HubProductEditorDataSource(new HttpClient(handler), TestSettings);
        var all = await source.LoadGroupOptionsAsync();
        var roots = HubProductEditorDataSource.FilterRootGroups(all);
        Assert.Equal(2, roots.Count);

        var partySubs = HubProductEditorDataSource.FilterSubGroups(all, "g-party");
        Assert.Equal(2, partySubs.Count);
        Assert.All(partySubs, s => Assert.Equal("g-party", s.ParentGroupId));

        var resolvedSub = HubProductEditorDataSource.ResolveCascadeSelection(all, "g-balloon");
        Assert.Equal("g-party", resolvedSub.RootGroupId);
        Assert.Equal("g-balloon", resolvedSub.SubGroupId);

        var resolvedRoot = HubProductEditorDataSource.ResolveCascadeSelection(all, "g-gift");
        Assert.Equal("g-gift", resolvedRoot.RootGroupId);
        Assert.Null(resolvedRoot.SubGroupId);

        var createdSub = await source.CreateGroupAsync("ریسه نوری", "g-party", "تزئینات تولد");
        Assert.Equal("g-party", createdSub.ParentGroupId);
        Assert.Equal("ریسه نوری", createdSub.RawName);
        Assert.Equal("تزئینات تولد / ریسه نوری", createdSub.Name);

        Assert.NotNull(postGroupBody);
        using var sentDoc = JsonDocument.Parse(postGroupBody!);
        Assert.Equal("g-party", sentDoc.RootElement.GetProperty("parent_group_id").GetString());
        Assert.Equal("ریسه نوری", sentDoc.RootElement.GetProperty("name").GetString());
        Assert.StartsWith("grp-", sentDoc.RootElement.GetProperty("group_id").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task CreateProductDetailedAsync_SurfacesNearDuplicate409AndPassesAcknowledgedCandidateOnRetry()
    {
        var callCount = 0;
        string? secondBody = null;
        var handler = new StubHandler(async request =>
        {
            callCount++;
            var body = await request.Content!.ReadAsStringAsync();
            if (callCount == 1)
            {
                return JsonResponse(HttpStatusCode.Conflict, """
                    {
                      "code": "NEAR_DUPLICATE_WARNING",
                      "message": "کالای مشابه در فهرست فروشگاه وجود دارد.",
                      "candidate_product_id": "prod-existing-77"
                    }
                    """);
            }

            secondBody = body;
            return JsonResponse(HttpStatusCode.Created, """
                {
                  "status": "CREATED",
                  "product": {
                    "product_id": "prod-new-88",
                    "name": "بادکنک کرومی طلایی",
                    "product_tag_number": 1088,
                    "version": 1
                  },
                  "stock_millis": 5000
                }
                """);
        });

        var source = new HubProductEditorDataSource(new HttpClient(handler), TestSettings);
        var initialRequest = new ProductEditorCreateRequest(
            Name: "بادکنک کرومی طلایی",
            UnitPriceRials: 260_000,
            InitialStockMillis: 5_000,
            GroupId: "g-balloon",
            OperatorFields: new[]
            {
                new ProductOperatorField("سایز", "۱۲ اینچ"),
                new ProductOperatorField("بسته", "۵۰ عددی")
            });

        var warning = await Assert.ThrowsAsync<ProductNearDuplicateException>(
            () => source.CreateProductDetailedAsync(initialRequest));
        Assert.Equal("prod-existing-77", warning.CandidateProductId);

        var created = await source.CreateProductDetailedAsync(
            initialRequest with { AcknowledgedCandidateId = warning.CandidateProductId });
        Assert.Equal("prod-new-88", created.ProductId);

        Assert.NotNull(secondBody);
        using var retryDoc = JsonDocument.Parse(secondBody!);
        Assert.Equal("prod-existing-77", retryDoc.RootElement.GetProperty("acknowledged_candidate_id").GetString());
        Assert.Equal("g-balloon", retryDoc.RootElement.GetProperty("group_id").GetString());
        Assert.Equal("سایز", retryDoc.RootElement.GetProperty("operator_fields")[0].GetProperty("key").GetString());
        Assert.Equal("بسته", retryDoc.RootElement.GetProperty("operator_fields")[1].GetProperty("key").GetString());
    }

    [Fact]
    public async Task CustomersDirectory_TracksOldestUnpaidInvoiceInJalaliCalendar()
    {
        var handler = new StubHandler(request =>
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("/customers", StringComparison.Ordinal))
            {
                return Task.FromResult(JsonResponse(HttpStatusCode.NotFound, """{"code":"NOT_FOUND"}"""));
            }

            return Task.FromResult(JsonResponse(HttpStatusCode.OK, """
                {
                  "items": [
                    {
                      "invoice_id": "inv-recent",
                      "status": "ISSUED",
                      "customer_name": "رضا احمدی",
                      "customer_phone": "09121112233",
                      "amount_rials": 900000,
                      "remaining_balance_rials": 400000,
                      "issued_at_utc": "2026-11-27T09:00:00Z"
                    },
                    {
                      "invoice_id": "inv-older",
                      "status": "ISSUED",
                      "customer_name": "رضا احمدی",
                      "customer_phone": "09121112233",
                      "amount_rials": 1200000,
                      "remaining_balance_rials": 500000,
                      "issued_at_utc": "2026-10-23T09:00:00Z"
                    }
                  ]
                }
                """));
        });

        var source = new HubCustomersDataSource(new HttpClient(handler), TestSettings);
        var result = await source.LoadDirectoryAsync();

        Assert.Single(result.Customers);
        var customer = result.Customers[0];
        Assert.Equal(900_000, customer.OutstandingRials);
        Assert.Equal("1405/08/01", customer.OldestUnpaidDisplay);
    }

    [Fact]
    public async Task HubStatusDataSource_MapsNestedHubStatusAndStatsV0AndBackupFileNameConvention()
    {
        var handler = new StubHandler(request =>
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("/status/v0", StringComparison.Ordinal))
            {
                return Task.FromResult(JsonResponse(HttpStatusCode.OK, """
                    {
                      "status": "OK",
                      "version": {
                        "state": "AVAILABLE",
                        "value": "1.1.0"
                      },
                      "last_sync": {
                        "state": "RECORDED",
                        "at_utc": "2026-11-27T11:30:00Z"
                      },
                      "last_backup": {
                        "state": "AVAILABLE",
                        "at_utc": "2026-11-26T19:30:00Z"
                      },
                      "free_disk": {
                        "state": "AVAILABLE",
                        "bytes": 10737418240
                      },
                      "sms": {
                        "state": "DISABLED",
                        "enabled": false,
                        "provider": "FarazSms",
                        "configuration_key": "FarazSms:Enabled"
                      }
                    }
                    """));
            }

            return Task.FromResult(JsonResponse(HttpStatusCode.OK, """
                {
                  "status": "OK",
                  "periods": {
                    "today": {
                      "invoice_count": 7,
                      "sales_rials": 8450000,
                      "payment_methods": {
                        "card_reader": { "invoice_count": 5, "sales_rials": 6000000 },
                        "card_to_card": { "invoice_count": 1, "sales_rials": 1450000 },
                        "cash": { "invoice_count": 1, "sales_rials": 1000000 },
                        "unknown": { "invoice_count": 0, "sales_rials": 0 }
                      }
                    }
                  }
                }
                """));
        });

        var source = new HubStatusDataSource(new HttpClient(handler), TestSettings);
        var status = await source.GetStatusAsync();
        var stats = await source.GetStatsAsync();

        Assert.Equal("1.1.0", status.VersionDisplay);
        Assert.Contains("1405/09/06", status.LastSyncDisplay, StringComparison.Ordinal);
        Assert.Contains("گیگابایت", status.FreeDiskDisplay, StringComparison.Ordinal);
        Assert.False(status.SmsEnabled);
        Assert.Equal("خاموش", status.SmsDisplay);

        Assert.Equal(7, stats.InvoiceCount);
        Assert.Equal(8_450_000, stats.SalesRials);

        var backupName = HubStatusDataSource.BuildBackupFileName(
            new DateTimeOffset(2026, 11, 27, 14, 5, 9, TimeSpan.Zero),
            Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee"));
        Assert.Equal("kandoo-hub-20261127T140509Z-aaaaaaaabbbbccccddddeeeeeeeeeeee.db", backupName);
    }

    [Fact]
    public void StoreLocalSettingsStore_PersistsSettingsWithoutAnySecretKeyFieldAndCountsReviewManifests()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"kandoo-settings-{Guid.NewGuid():N}");
        var captureDir = Path.Combine(tempRoot, "captures");
        Directory.CreateDirectory(captureDir);
        try
        {
            File.WriteAllText(Path.Combine(captureDir, "job-01.review.json"), """{"status":"REVIEW"}""");
            File.WriteAllText(Path.Combine(captureDir, "job-02.review.json"), """{"status":"REVIEW"}""");
            File.WriteAllText(Path.Combine(captureDir, "job-03.review.json"), """{"status":"APPROVED"}""");
            File.WriteAllText(Path.Combine(captureDir, "job-02.spl"), "raw");

            var store = new StoreLocalSettingsStore(tempRoot);
            var saved = store.Save(new StoreLocalSettingsRecord(
                StoreName: "فروشگاه لوازم تولد کندو",
                ManagerName: "مریم رضایی",
                ManagerPhone: "۰۹۱۲۳۴۵۶۷۸۹",
                SmsEnabled: true,
                SmsSenderLine: "۳۰۰۰۸۸۱۰",
                SmsTestPhone: "۰۹۳۵۱۱۱۲۲۳۳",
                BackupDirectory: Path.Combine(tempRoot, "backups"),
                BackupSchedule: "هر شب ساعت ۲۳:۰۰",
                DefaultPrintCustomerInvoice: false,
                PrinterName: "EPSON TM-T20",
                CaptureEnabled: true,
                SpoolDirectory: @"C:\Spool",
                CaptureDirectory: captureDir));

            Assert.Equal("09123456789", saved.ManagerPhone);
            Assert.Equal("30008810", saved.SmsSenderLine);
            Assert.Equal("09351112233", saved.SmsTestPhone);

            var rawJson = File.ReadAllText(store.FilePath);
            Assert.DoesNotContain("api_key", rawJson, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("password", rawJson, StringComparison.OrdinalIgnoreCase);

            var reloaded = store.Load();
            Assert.Equal("فروشگاه لوازم تولد کندو", reloaded.StoreName);
            Assert.Equal("EPSON TM-T20", reloaded.PrinterName);
            Assert.True(reloaded.CaptureEnabled);
            Assert.Equal(2, StoreLocalSettingsStore.CountPendingCaptureReviewManifests(captureDir));
        }
        finally
        {
            Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public async Task IssuePairingGrantAsync_PostsExactContractAndParsesSingleUseCompanionGrant()
    {
        var hubDeviceId = Guid.Parse("99999999-8888-7777-6666-555555555555");
        string? sentBody = null;
        var handler = new StubHandler(async request =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.EndsWith($"/v1/stores/{TestSettings.StoreId:D}/pairing-grants", request.RequestUri!.AbsoluteUri, StringComparison.Ordinal);
            sentBody = await request.Content!.ReadAsStringAsync();

            return JsonResponse(HttpStatusCode.OK, $$"""
                {
                  "status": "PAIRING_QR_ISSUED",
                  "qr": {
                    "protocol_version": "0",
                    "pairing_id": "pair-grant-42",
                    "store_id": "{{TestSettings.StoreId}}",
                    "hub_device_id": "{{hubDeviceId}}",
                    "device_role": "COMPANION",
                    "operator_level": "OPERATOR",
                    "hub_endpoint": "https://192.168.1.20:8443",
                    "nonce": "AB12CD34EF567890",
                    "issued_at": "2026-11-27T12:00:00Z",
                    "expires_at": "2026-11-27T12:05:00Z",
                    "single_use": true
                  }
                }
                """);
        });

        var suggested = HubDeviceAdministrationDataSource.SuggestCompanionHttpsEndpoint("https://127.0.0.1:8443");
        Assert.StartsWith("https://", suggested, StringComparison.Ordinal);
        Assert.DoesNotContain("127.0.0.1", suggested, StringComparison.Ordinal);

        var source = new HubDeviceAdministrationDataSource(new HttpClient(handler), TestSettings);
        var grant = await source.IssuePairingGrantAsync(
            hubDeviceId,
            "https://192.168.1.20:8443",
            DeviceLevels.FromOptionIndex(1));

        Assert.Equal("pair-grant-42", grant.PairingId);
        Assert.Equal(DeviceLevels.Operator, grant.OperatorLevel);
        Assert.Equal("AB12CD-7890", grant.DisplayCode);

        Assert.NotNull(sentBody);
        using var doc = JsonDocument.Parse(sentBody!);
        Assert.Equal(hubDeviceId, doc.RootElement.GetProperty("hub_device_id").GetGuid());
        Assert.Equal("https://192.168.1.20:8443", doc.RootElement.GetProperty("hub_endpoint").GetString());
        Assert.Equal("OPERATOR", doc.RootElement.GetProperty("requested_level").GetString());
    }

    [Fact]
    public void AccountingEnhancements_FormatsProViewJalaliDateCustomPeriodAndTopSellingProducts()
    {
        using var summaryDoc = JsonDocument.Parse("""
            {
              "generated_at_utc": "2026-11-27T10:00:00Z",
              "payment_methods": {},
              "receivables": {},
              "stock_value": {},
              "profit": {},
              "professional": {
                "ledger": [
                  { "account": "فروش کالا", "debit_rials": 0, "credit_rials": 1500000 }
                ]
              }
            }
            """);
        var summary = HubAccountingDataSource.ParseSummary(summaryDoc.RootElement);
        Assert.Equal("1405/09/06", summary.GeneratedJalaliDateDisplay);

        using var invoicesDoc = JsonDocument.Parse("""
            {
              "items": [
                {
                  "status": "ISSUED",
                  "line_items": [
                    { "name": "بادکنک کرومی", "quantity_millis": 3000, "line_total_rials": 750000 },
                    { "name": "شمع طلایی", "quantity_millis": 2000, "line_total_rials": 300000 }
                  ]
                },
                {
                  "status": "CANCELLED",
                  "line_items": [
                    { "name": "کالای لغوشده", "quantity_millis": 9000, "line_total_rials": 9000000 }
                  ]
                },
                {
                  "status": "ISSUED",
                  "line_items": [
                    { "name": "بادکنک کرومی", "quantity_millis": 2000, "line_total_rials": 500000 }
                  ]
                }
              ]
            }
            """);
        var top = HubAccountingDataSource.ExtractTopSellingProducts(invoicesDoc.RootElement);
        Assert.Equal(2, top.Count);
        Assert.Equal("بادکنک کرومی", top[0].ProductName);
        Assert.Equal(5_000, top[0].QuantityMillis);
        Assert.Equal(1_250_000, top[0].AmountRials);
    }

    [Fact]
    public async Task EdgeCaseHardening_HandlesArabicIndicDigitsNegativeInputsLongRtlNamesAndNetworkDrop()
    {
        // Arabic-Indic digits (٠١٢٣٤٥٦٧٨٩) + Persian thousand separator (٬) + zero stock allowed on create
        var longPersianName = new string('آ', 120) + " — بادکنک آرایی ویژه جشن سالگرد";
        Assert.True(HubProductEditorDataSource.TryValidateCreateForm(
            longPersianName,
            "١٬٢٥٠٬٠٠٠",
            "٠",
            "٩٠٠٬٠٠٠",
            "٢٠٤",
            out var unitPrice,
            out var stockMillis,
            out var purchasePrice,
            out var tagNo,
            out _));
        Assert.Equal(1_250_000, unitPrice);
        Assert.Equal(0, stockMillis);
        Assert.Equal(900_000, purchasePrice);
        Assert.Equal(204, tagNo);

        // Negative price and negative stock must be rejected
        Assert.False(HubProductEditorDataSource.TryValidateCreateForm(
            "کالای تستی", "-100", "5", null, null,
            out _, out _, out _, out _, out var negPriceErr));
        Assert.NotEmpty(negPriceErr);

        Assert.False(HubProductEditorDataSource.TryValidateCreateForm(
            "کالای تستی", "100000", "-1", null, null,
            out _, out _, out _, out _, out var negStockErr));
        Assert.NotEmpty(negStockErr);

        // Zero stock delta in adjustment must be rejected
        Assert.False(HubProductEditorDataSource.TryValidateStockAdjustment(
            10_000, "۰", "شمارش", out _, out _, out var zeroDeltaErr));
        Assert.NotEmpty(zeroDeltaErr);

        // Network drop mid-action surfaces HttpRequestException cleanly (not swallowed or converted to silent empty data)
        var droppingHandler = new StubHandler(_ =>
            throw new HttpRequestException("Simulated Wi-Fi disconnect mid-request"));
        var statusSource = new HubStatusDataSource(new HttpClient(droppingHandler), TestSettings);
        await Assert.ThrowsAsync<HttpRequestException>(() => statusSource.GetStatusAsync());

        var accountingSource = new HubAccountingDataSource(new HttpClient(droppingHandler), TestSettings);
        await Assert.ThrowsAsync<HttpRequestException>(() => accountingSource.LoadSummaryAsync());
    }

    [Fact]
    public void OwnedXamlPages_VerifyRtlWindowChromeStaticResourcesTargetTypesAndErrorStates()
    {
        var repoRoot = LocateRepositoryRoot();
        var appDir = Path.Combine(repoRoot, "src", "Kandoo.App");
        var tokensPath = Path.Combine(appDir, "Resources", "DesignTokens.xaml");
        var appCsPath = Path.Combine(appDir, "App.xaml.cs");

        var tokensXml = XDocument.Load(tokensPath);
        XNamespace xNs = "http://schemas.microsoft.com/winfx/2009/xaml";

        var definedResources = new Dictionary<string, (string ElementName, string? TargetType)>(StringComparer.Ordinal);
        foreach (var el in tokensXml.Root!.Elements())
        {
            var key = el.Attribute(xNs + "Key")?.Value;
            if (!string.IsNullOrEmpty(key))
            {
                definedResources[key] = (el.Name.LocalName, el.Attribute("TargetType")?.Value);
            }
        }

        // PM-017 dark mode: the owned screens merge src/Kandoo.App/StoreTheme.xaml as a page-level
        // dictionary, so the keys they reference live there as well. Both dictionaries are merged
        // into the page at runtime, which is what "defined" means for this check.
        var storeThemePath = Path.Combine(appDir, "StoreTheme.xaml");
        Assert.True(File.Exists(storeThemePath), "Expected src/Kandoo.App/StoreTheme.xaml (C-WIN-B light+dark ladder).");
        foreach (var el in XDocument.Load(storeThemePath).Root!.Elements())
        {
            var key = el.Attribute(xNs + "Key")?.Value;
            if (!string.IsNullOrEmpty(key) && !definedResources.ContainsKey(key))
            {
                definedResources[key] = (el.Name.LocalName, el.Attribute("TargetType")?.Value);
            }
        }

        // Verify PageStyle enforces RightToLeft page content while App.CreateWindow enforces LeftToRight window chrome (title-bar buttons on right).
        Assert.True(definedResources.TryGetValue("PageStyle", out var pageStyleMeta));
        Assert.Equal("ContentPage", pageStyleMeta.TargetType);
        var tokensRaw = File.ReadAllText(tokensPath);
        Assert.Contains("Property=\"FlowDirection\" Value=\"RightToLeft\"", tokensRaw, StringComparison.Ordinal);

        var appCsRaw = File.ReadAllText(appCsPath);
        Assert.Contains("CreateWindow", appCsRaw, StringComparison.Ordinal);
        Assert.Contains("window.FlowDirection = FlowDirection.LeftToRight", appCsRaw, StringComparison.Ordinal);

        string[] ownedPages =
        {
            "ProductsPage.xaml",
            "ProductEditorPage.xaml",
            "CustomersPage.xaml",
            "ReceivablesPage.xaml",
            "ReturnsPage.xaml",
            "SettingsPage.xaml",
            "DevicesPage.xaml",
            "AccountingPage.xaml",
            "StatesPage.xaml"
        };

        var staticResourceRegex = new Regex(@"\{StaticResource\s+([A-Za-z0-9_]+)\}", RegexOptions.Compiled);

        foreach (var fileName in ownedPages)
        {
            var fullPath = Path.Combine(appDir, fileName);
            Assert.True(File.Exists(fullPath), $"Expected owned page {fileName} to exist.");

            var rawXaml = File.ReadAllText(fullPath);
            Assert.DoesNotContain("<RoundRectangle", rawXaml, StringComparison.Ordinal);

            var doc = XDocument.Load(fullPath);
            Assert.Equal("ContentPage", doc.Root!.Name.LocalName);
            Assert.Equal("{StaticResource PageStyle}", doc.Root.Attribute("Style")?.Value);

            foreach (Match match in staticResourceRegex.Matches(rawXaml))
            {
                var resourceKey = match.Groups[1].Value;
                Assert.True(
                    definedResources.ContainsKey(resourceKey),
                    $"{fileName} references undefined StaticResource '{resourceKey}'.");
            }

            foreach (var element in doc.Descendants())
            {
                var styleAttr = element.Attribute("Style")?.Value;
                if (styleAttr is null)
                    continue;

                var m = staticResourceRegex.Match(styleAttr);
                if (!m.Success)
                    continue;

                var styleKey = m.Groups[1].Value;
                var (_, targetType) = definedResources[styleKey];
                Assert.True(
                    string.Equals(element.Name.LocalName, targetType, StringComparison.Ordinal),
                    $"{fileName}: Style '{styleKey}' has TargetType='{targetType}' but was applied to <{element.Name.LocalName}>.");
            }
        }

        // Verify States.dc.html retry + copy-report coverage across all list/hub pages.
        string[] listAndHubPages =
        {
            "ProductsPage.xaml",
            "CustomersPage.xaml",
            "ReceivablesPage.xaml",
            "ReturnsPage.xaml",
            "SettingsPage.xaml",
            "DevicesPage.xaml",
            "AccountingPage.xaml",
            "StatesPage.xaml"
        };
        foreach (var pageName in listAndHubPages)
        {
            var content = File.ReadAllText(Path.Combine(appDir, pageName));
            Assert.Contains("تلاش دوباره", content, StringComparison.Ordinal);
            Assert.Contains("کپی گزارش خطا", content, StringComparison.Ordinal);
        }

        // Verify SettingsPage omits unapproved [؟] Holoo consent per Settings.dc.html.
        var settingsXaml = File.ReadAllText(Path.Combine(appDir, "SettingsPage.xaml"));
        Assert.DoesNotContain("اجازه می‌دهم کندو", settingsXaml, StringComparison.Ordinal);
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
