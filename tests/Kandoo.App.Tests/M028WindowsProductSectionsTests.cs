using System.Net;
using System.Text;
using System.Text.Json;
using Kandoo.Core;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// M-028 §4–§8 on the Windows head (PO rulings 2026-12-06): barcode entry, the products list with
/// the digit tag and the barcode plus a confirmed soft delete, the edit form preselecting the saved
/// group and subgroup, a stock edit that never demands a reason, and the «مدیریت گروه‌ها» screen.
/// </summary>
public sealed class M028WindowsProductSectionsTests
{
    private static readonly HubConnectionSettings TestSettings = new(
        "https://hub.kandoo.local:8443",
        Guid.Parse("11111111-2222-3333-4444-555555555555"),
        "tok_owner_session");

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

    private static string AppFile(string name) =>
        File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "Kandoo.App", name), Encoding.UTF8);

    // ---------------------------------------------------------------- §3 duplicate product

    [Fact]
    public async Task Section3_AnExactDuplicateRaisesTheOpenForEditingPath()
    {
        var handler = new StubHandler(_ => Task.FromResult(JsonResponse(
            HttpStatusCode.Conflict,
            """{"status":"EXACT_DUPLICATE","candidate_product_id":"p-9"}""")));

        using var client = new HttpClient(handler);
        var source = new HubProductEditorDataSource(client, TestSettings);

        var duplicate = await Assert.ThrowsAsync<ProductExactDuplicateException>(() =>
            source.CreateProductDetailedAsync(new ProductEditorCreateRequest(
                Name: "بادکنک کرومی",
                UnitPriceRials: 250_000,
                InitialStockMillis: 0,
                Color: "سبز")));
        Assert.Equal("p-9", duplicate.CandidateProductId);

        // The form states it in the PO's words and offers the button that opens the existing product.
        var codeBehind = AppFile("ProductEditorPage.xaml.cs");
        Assert.Contains("این کالا قبلاً ثبت شده است", codeBehind, StringComparison.Ordinal);
        Assert.Contains("باز کردن برای ویرایش", codeBehind, StringComparison.Ordinal);
        Assert.Contains("await OpenExistingProductAsync(duplicate.CandidateProductId)", codeBehind,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Section3_ADuplicateBarcodeIsReportedAsSuch()
    {
        var handler = new StubHandler(_ => Task.FromResult(JsonResponse(
            HttpStatusCode.Conflict,
            """{"status":"DUPLICATE_BARCODE"}""")));

        using var client = new HttpClient(handler);
        var source = new HubProductEditorDataSource(client, TestSettings);

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            source.CreateProductDetailedAsync(new ProductEditorCreateRequest(
                Name: "شمع",
                UnitPriceRials: 100_000,
                InitialStockMillis: 0,
                Barcode: "6260101234567")));
        Assert.Contains("بارکد", failure.Message, StringComparison.Ordinal);
    }

    // ---------------------------------------------------------------- §4 barcode entry

    [Fact]
    public void Section4_BarcodeIsAPlainTextFieldWithTheAgreedLabelAndNoImageUpload()
    {
        var xaml = AppFile("ProductEditorPage.xaml");

        Assert.Contains("Text=\"بارکد\"", xaml, StringComparison.Ordinal);
        Assert.Contains("[با بارکدخوان وارد کنید یا تایپ کنید]", xaml, StringComparison.Ordinal);
        Assert.Contains("SemanticProperties.Description=\"بارکد (با بارکدخوان وارد کنید یا تایپ کنید)\"",
            xaml, StringComparison.Ordinal);
        // §4: no image upload anywhere on the product form.
        Assert.DoesNotContain("FilePicker", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("MediaPicker", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void Section4_EnterInTheBarcodeFieldMovesTheCursorAndNeverSubmits()
    {
        var codeBehind = AppFile("ProductEditorPage.xaml.cs");

        // The only Completed handler for the barcode field focuses the next control.
        Assert.Contains(
            "CreateLegacyCodeEntry.Completed += (_, _) => CreateGroupPicker.Focus();",
            codeBehind,
            StringComparison.Ordinal);
        Assert.DoesNotContain("CreateLegacyCodeEntry.Completed += (_, _) => OnCreateSaveClicked",
            codeBehind, StringComparison.Ordinal);
        Assert.DoesNotContain("CreateLegacyCodeEntry.Completed += (_, _) => OnCreateSaveAndNextClicked",
            codeBehind, StringComparison.Ordinal);
        // And the XAML does not wire the entry to a save handler at all.
        Assert.DoesNotContain("CreateLegacyCodeEntry\" ReturnType=\"Done\"", AppFile("ProductEditorPage.xaml"),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Section4_BarcodeReachesTheHubOnCreateAndOnEdit()
    {
        var bodies = new List<string>();
        var handler = new StubHandler(async request =>
        {
            bodies.Add(request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync());
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/products", StringComparison.Ordinal))
            {
                return JsonResponse(HttpStatusCode.OK, """
                    {
                      "status": "CREATED",
                      "product": { "product_id": "p-1", "product_tag_number": 11, "version": 1 },
                      "stock_millis": 0
                    }
                    """);
            }

            if (path.EndsWith("/products/p-1", StringComparison.Ordinal))
            {
                return JsonResponse(HttpStatusCode.OK, """
                    {
                      "status": "SUCCEEDED",
                      "response": { "product_id": "p-1", "version": 2, "stock_millis": 0 },
                      "current_version": 2
                    }
                    """);
            }

            return JsonResponse(HttpStatusCode.OK, "{}");
        });

        using var client = new HttpClient(handler);
        var source = new HubProductEditorDataSource(client, TestSettings);

        await source.CreateProductDetailedAsync(new ProductEditorCreateRequest(
            Name: "شمع",
            UnitPriceRials: 100_000,
            InitialStockMillis: 0,
            Barcode: "6260101234567"));

        await source.UpdateProductDetailedAsync(new ProductEditorUpdateRequest(
            ProductId: "p-1",
            BaseVersion: 1,
            Barcode: "6260109999999",
            IncludeBarcode: true));

        Assert.Contains(bodies, body =>
            body.Contains("\"barcode\":\"6260101234567\"", StringComparison.Ordinal));
        Assert.Contains(bodies, body =>
            body.Contains("\"barcode\":\"6260109999999\"", StringComparison.Ordinal));
    }

    // ---------------------------------------------------------------- §5 products list

    [Fact]
    public void Section5_TheListShowsTheDigitTagAndTheBarcodeInTheirOwnColumns()
    {
        var xaml = AppFile("ProductsPage.xaml");

        Assert.Contains("Text=\"کد رقمی\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Text=\"بارکد\"", xaml, StringComparison.Ordinal);
        // Header and rows must agree on the column count, otherwise the two labels drift apart.
        Assert.Contains("ColumnDefinitions=\"90,2*,150,130,90,120,170\"", xaml, StringComparison.Ordinal);

        var codeBehind = AppFile("ProductsPage.xaml.cs");
        Assert.Contains("new ColumnDefinition(new GridLength(150))", codeBehind, StringComparison.Ordinal);
        Assert.Contains("Text = string.IsNullOrWhiteSpace(row.Barcode) ? \"—\" : row.Barcode!",
            codeBehind, StringComparison.Ordinal);
    }

    [Fact]
    public void Section5_DeleteAsksForConfirmationAndSaysWhatSurvives()
    {
        var codeBehind = AppFile("ProductsPage.xaml.cs");

        Assert.Contains("Text = \"حذف\"", codeBehind, StringComparison.Ordinal);
        Assert.Contains("ConfirmDeleteAsync(row)", codeBehind, StringComparison.Ordinal);
        Assert.Contains("await KandooDialog.ShowAsync(", codeBehind, StringComparison.Ordinal);
        Assert.Contains("\"حذف کالا\"", codeBehind, StringComparison.Ordinal);
        // The confirmation must promise exactly the soft delete: history stays.
        Assert.Contains("فاکتورهای قبلی و رویدادهای موجودی آن دست‌نخورده می‌مانند",
            codeBehind, StringComparison.Ordinal);
        Assert.Contains("await source.RetireProductAsync(row.ProductId, row.Version)",
            codeBehind, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Section5_DeletePostsToTheRetireRoute()
    {
        HttpRequestMessage? captured = null;
        string? body = null;
        var handler = new StubHandler(async request =>
        {
            captured = request;
            body = request.Content is null ? null : await request.Content.ReadAsStringAsync();
            return JsonResponse(HttpStatusCode.OK, """{"status":"RETIRED","version":2}""");
        });

        using var client = new HttpClient(handler);
        var source = new HubProductEditorDataSource(client, TestSettings);
        await source.RetireProductAsync("p-42", baseVersion: 3);

        Assert.Equal(HttpMethod.Post, captured!.Method);
        Assert.EndsWith("/v1/stores/11111111-2222-3333-4444-555555555555/products/p-42/retire",
            captured.RequestUri!.AbsolutePath, StringComparison.Ordinal);
        Assert.Contains("\"base_version\":3", body!, StringComparison.Ordinal);
    }

    // ---------------------------------------------------------------- §6 group preselect

    [Fact]
    public void Section6_ReopeningAProductPreselectsItsGroupAndSubgroup()
    {
        var groups = new[]
        {
            new GroupOption("G-ROOT", "بادکنک", null, "بادکنک"),
            new GroupOption("G-SUB", "بادکنک / کرومی", "G-ROOT", "کرومی")
        };

        var (rootId, subId) = HubProductEditorDataSource.ResolveCascadeSelection(groups, "G-SUB");
        Assert.Equal("G-ROOT", rootId);
        Assert.Equal("G-SUB", subId);

        // The subgroup list under that group is exactly the one the picker fills from.
        var subgroups = HubProductEditorDataSource.FilterSubGroups(groups, rootId);
        Assert.Equal("G-SUB", Assert.Single(subgroups).GroupId);

        // A root-only product keeps «بدون زیرگروه».
        var (rootOnlyId, rootOnlySub) = HubProductEditorDataSource.ResolveCascadeSelection(groups, "G-ROOT");
        Assert.Equal("G-ROOT", rootOnlyId);
        Assert.Null(rootOnlySub);
    }

    [Fact]
    public void Section6_TheEditFormLoadsGroupsAfterTheProductIsKnown()
    {
        var codeBehind = AppFile("ProductEditorPage.xaml.cs");

        Assert.Contains("selectedGroupKey: _editingProduct?.GroupId", codeBehind, StringComparison.Ordinal);
        Assert.Contains("RefreshSubGroupPicker(rootId, subPicker, subId, isEdit);", codeBehind,
            StringComparison.Ordinal);
        Assert.Contains("EditBarcodeEntry.Text = product.Barcode ?? string.Empty;", codeBehind,
            StringComparison.Ordinal);
    }

    // ---------------------------------------------------------------- §7 stock edit

    [Fact]
    public void Section7_AStockEditWithoutAnyReasonGoesThrough()
    {
        Assert.True(HubProductEditorDataSource.TryValidateStockAdjustment(
            5_000, "2", null, out var nextMillis, out var deltaMillis, out var error));
        Assert.Equal(2_000, deltaMillis);
        Assert.Equal(7_000, nextMillis);
        Assert.Empty(error);

        // The quantity still has to be a non-zero signed number, and stock may not go negative.
        Assert.False(HubProductEditorDataSource.TryValidateStockAdjustment(
            5_000, "0", null, out _, out _, out var zeroError));
        Assert.NotEmpty(zeroError);
        Assert.False(HubProductEditorDataSource.TryValidateStockAdjustment(
            1_000, "−۲", null, out _, out _, out var negativeError));
        Assert.Contains("منفی", negativeError);
    }

    [Fact]
    public void Section7_TheQuickChoicesMapToTheHubCodesAndNoChoiceMeansNoField()
    {
        Assert.Null(HubProductEditorDataSource.ResolveStockReason(null));
        Assert.Null(HubProductEditorDataSource.ResolveStockReason("   "));
        Assert.Equal(StockEditReasons.Receipt, HubProductEditorDataSource.ResolveStockReason("ورود کالا"));
        Assert.Equal(StockEditReasons.Count, HubProductEditorDataSource.ResolveStockReason("شمارش انبار"));
        Assert.Equal(StockEditReasons.Damage, HubProductEditorDataSource.ResolveStockReason("خرابی"));
        Assert.Equal(StockEditReasons.Correction, HubProductEditorDataSource.ResolveStockReason("اصلاح اشتباه"));
        Assert.Equal(StockEditReasons.Count, HubProductEditorDataSource.ResolveStockReason("STOCK_COUNT"));
        // Free text that is not one of the offered choices cannot become a Hub code.
        Assert.Null(HubProductEditorDataSource.ResolveStockReason("با مدیر صحبت شد"));
    }

    [Fact]
    public void Section7_TheFormOffersTheFourChoicesAndDropsTheMandatoryReason()
    {
        var xaml = AppFile("ProductEditorPage.xaml");

        Assert.DoesNotContain("دلیل (الزامی)", xaml, StringComparison.Ordinal);
        Assert.Contains("Text=\"دلیل (اختیاری)\"", xaml, StringComparison.Ordinal);
        foreach (var (_, label) in StockEditReasons.Choices)
        {
            Assert.Contains($"Text=\"{label}\"", xaml, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("StockReasonEntry", xaml, StringComparison.Ordinal);
        Assert.Contains("StockReason: HubProductEditorDataSource.ResolveStockReason(_selectedStockReasonCode)",
            AppFile("ProductEditorPage.xaml.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Section7_TheChosenReasonTravelsAsStockReasonAndIsOptional()
    {
        var bodies = new List<string>();
        var handler = new StubHandler(async request =>
        {
            bodies.Add(request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync());
            return JsonResponse(HttpStatusCode.OK, """
                {
                  "status": "SUCCEEDED",
                  "response": { "product_id": "p-1", "version": 2, "stock_millis": 4000 },
                  "current_version": 2
                }
                """);
        });

        using var client = new HttpClient(handler);
        var source = new HubProductEditorDataSource(client, TestSettings);

        await source.UpdateProductDetailedAsync(new ProductEditorUpdateRequest(
            ProductId: "p-1",
            BaseVersion: 1,
            StockMillis: 4_000,
            StockReason: HubProductEditorDataSource.ResolveStockReason("شمارش انبار")));
        await source.UpdateProductDetailedAsync(new ProductEditorUpdateRequest(
            ProductId: "p-1",
            BaseVersion: 2,
            StockMillis: 3_000,
            StockReason: HubProductEditorDataSource.ResolveStockReason(null)));

        Assert.Contains(bodies, body => body.Contains("\"stock_reason\":\"STOCK_COUNT\"", StringComparison.Ordinal));
        var withoutReason = bodies.Last();
        Assert.DoesNotContain("stock_reason", withoutReason, StringComparison.Ordinal);
    }

    // ---------------------------------------------------------------- §8 group management

    [Fact]
    public void Section8_TheProductsPageCarriesTheGroupManagementSurface()
    {
        var productsXaml = AppFile("ProductsPage.xaml");
        Assert.Contains("Text=\"مدیریت گروه‌ها\"", productsXaml, StringComparison.Ordinal);
        Assert.Contains("Clicked=\"OnProductGroupsClicked\"", productsXaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"GroupsPanel\"", productsXaml, StringComparison.Ordinal);
        Assert.Contains("Text=\"+ گروه\"", productsXaml, StringComparison.Ordinal);
        Assert.Contains("Text=\"ذخیره\"", productsXaml, StringComparison.Ordinal);
        Assert.Contains("Text=\"انصراف\"", productsXaml, StringComparison.Ordinal);

        var codeBehind = AppFile("ProductsPage.xaml.cs");
        Assert.Contains("GroupsPanel.IsVisible = true;", codeBehind, StringComparison.Ordinal);
        Assert.Contains("BeginGroupRename(root)", codeBehind, StringComparison.Ordinal);
        Assert.Contains("BeginAddSubgroup(root)", codeBehind, StringComparison.Ordinal);
        Assert.Contains("ConfirmDeleteGroupAsync(root, rootProducts, isSubgroup: false)", codeBehind,
            StringComparison.Ordinal);
        Assert.Contains("BeginGroupRename(sub)", codeBehind, StringComparison.Ordinal);
        Assert.Contains("ConfirmDeleteGroupAsync(sub, sub.ProductCount, isSubgroup: true)", codeBehind, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"NewGroupToggleButton\"", productsXaml, StringComparison.Ordinal);
        Assert.Contains("Clicked=\"OnNewGroupToggleClicked\"", productsXaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"CreateGroupRow\"\n                              IsVisible=\"False\"", productsXaml.Replace("\r\n", "\n", StringComparison.Ordinal), StringComparison.Ordinal);
        var closeStart = codeBehind.IndexOf("private async void OnCloseGroupsClicked", StringComparison.Ordinal);
        var closeEnd = codeBehind.IndexOf("private bool GroupPanelHasUnsavedInput", closeStart, StringComparison.Ordinal);
        Assert.True(closeStart >= 0 && closeEnd > closeStart);
        var close = codeBehind[closeStart..closeEnd];
        Assert.Contains("GroupPanelHasUnsavedInput()", close, StringComparison.Ordinal);
        Assert.Contains("await KandooDialog.ShowAsync", close, StringComparison.Ordinal);
        Assert.Contains("if (!close)", close, StringComparison.Ordinal);
        Assert.Contains("ResetGroupPanel();", close, StringComparison.Ordinal);
        Assert.True(close.IndexOf("await KandooDialog.ShowAsync", StringComparison.Ordinal) < close.IndexOf("ResetGroupPanel();", StringComparison.Ordinal));
        var resetStart = codeBehind.IndexOf("private void ResetGroupPanel()", StringComparison.Ordinal);
        var resetEnd = codeBehind.IndexOf("private void OnNewGroupToggleClicked", resetStart, StringComparison.Ordinal);
        Assert.True(resetStart >= 0 && resetEnd > resetStart);
        var reset = codeBehind[resetStart..resetEnd];
        Assert.Contains("_selectedRootId = null;", reset, StringComparison.Ordinal);
        Assert.Contains("_selectedSubId = null;", reset, StringComparison.Ordinal);
        Assert.Contains("_groupActions.Add(groupRow);", codeBehind, StringComparison.Ordinal);
        Assert.Contains("_subgroupActions.Add(subRow);", codeBehind, StringComparison.Ordinal);
        // The delete confirmation carries the affected count and says what happens to the products.
        Assert.Contains("به «بدون گروه» منتقل می‌شود", codeBehind, StringComparison.Ordinal);
        Assert.Contains("در گروه بالای آن باقی می‌ماند", codeBehind, StringComparison.Ordinal);
        // A duplicate at the same level is reported in the Hub's own words.
        Assert.Contains("DUPLICATE_GROUP_NAME", codeBehind, StringComparison.Ordinal);
        // There is no separate screen: one products XAML keeps the design-evidence map honest.
        Assert.False(File.Exists(Path.Combine(
            FindRepoRoot(), "src", "Kandoo.App", "ProductGroupsPage.xaml")));
    }

    [Fact]
    public async Task Section8_RenameAndDeleteUseTheDocumentedRoutes()
    {
        var requests = new List<(HttpMethod Method, string Path, string? Body)>();
        var handler = new StubHandler(async request =>
        {
            var body = request.Content is null ? null : await request.Content.ReadAsStringAsync();
            requests.Add((request.Method, request.RequestUri!.AbsolutePath, body));
            if (request.RequestUri.AbsolutePath.EndsWith("/delete", StringComparison.Ordinal))
            {
                return JsonResponse(HttpStatusCode.OK, """
                    {"status":"DELETED","group_id":"G-ROOT","affected_products":3,"deleted_group_ids":["G-ROOT","G-SUB"]}
                    """);
            }

            if (request.Method == HttpMethod.Patch)
            {
                return JsonResponse(HttpStatusCode.OK, """{"status":"RENAMED","group_id":"G-ROOT","name":"شمع"}""");
            }

            return JsonResponse(HttpStatusCode.OK, """
                {
                  "status": "OK",
                  "groups": [
                    { "group_id": "G-ROOT", "parent_group_id": null, "name": "شمع", "is_active": true, "product_count": 3 },
                    { "group_id": "G-SUB", "parent_group_id": "G-ROOT", "name": "طلایی", "is_active": true, "product_count": 2 }
                  ]
                }
                """);
        });

        using var client = new HttpClient(handler);
        var source = new HubProductEditorDataSource(client, TestSettings);

        await source.RenameGroupAsync("G-ROOT", "شمع");
        var outcome = await source.DeleteGroupAsync("G-ROOT");
        var groups = await source.LoadGroupOptionsAsync();

        Assert.Equal(3, outcome.AffectedProducts);
        Assert.Equal(new[] { "G-ROOT", "G-SUB" }, outcome.DeletedGroupIds);
        Assert.Contains(requests, r =>
            r.Method == HttpMethod.Patch &&
            r.Path.EndsWith("/product-groups/G-ROOT", StringComparison.Ordinal));
        Assert.Contains(requests, r =>
            r.Method == HttpMethod.Post &&
            r.Path.EndsWith("/product-groups/G-ROOT/delete", StringComparison.Ordinal));

        // The product count from the Hub is what the screen shows before a delete.
        Assert.Equal(3, groups.Single(g => g.GroupId == "G-ROOT").ProductCount);
        Assert.Equal(2, groups.Single(g => g.GroupId == "G-SUB").ProductCount);
    }

    private static HttpResponseMessage JsonResponse(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private sealed class StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) => responder(request);
    }
}
