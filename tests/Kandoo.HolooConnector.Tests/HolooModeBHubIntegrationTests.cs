using System.Text.Json;
using Kandoo.Core;
using Kandoo.Hub;
using Xunit;

namespace Kandoo.HolooConnector.Tests;

public sealed class HolooModeBHubIntegrationTests
{
    private static readonly Guid TestStoreId = Guid.Parse("11111111-2222-4333-8444-555555555555");
    private static readonly Guid TestDeviceId = Guid.Parse("aaaaaaaa-bbbb-4ccc-8ddd-eeeeeeeeeeee");
    private static readonly Guid TestOwnerId = Guid.Parse("99999999-8888-4777-8666-555555555555");
    private static readonly DateTimeOffset T0 = new(2026, 11, 29, 8, 30, 0, TimeSpan.Zero);

    [Fact]
    public void HolooInvoiceReviewImporter_Accepts_And_Issues_Through_Real_ModeBReviewService_After_Phone_Confirmation()
    {
        var clock = new FixedClock(T0);
        using var hubStore = new SqliteHubStore("Data Source=:memory:;Pooling=False", clock: clock);
        var operatorSession = hubStore.IssueOwnerSession(
            TestStoreId, TestDeviceId, TestOwnerId, "holoo-modeb-session-1", T0, T0.AddHours(2));
        var reviewService = new ModeBReviewService(
            hubStore,
            new HubOperationService(hubStore, hubStore, clock, new HubReplicationOptions()),
            clock);

        var shadow = new HolooShadowStore { SchemaVersion = "H1-6" };
        shadow.UpsertProduct(new ShadowProduct
        {
            ProductCode = "P100",
            ProductName = "دریل شارژی مصنوعی",
            ExplicitSalePrice = 4_500_000m,
            SchemaVersion = "H1-6",
            ImportedAt = T0,
        });
        shadow.UpsertCustomer(new ShadowCustomer
        {
            CustomerCode = "C100",
            CustomerName = "رضا",
            CustomerFamily = "نمونه",
            Mobile = "09123456789",
            SchemaVersion = "H1-6",
            ImportedAt = T0,
        });
        shadow.UpsertInvoice(new ShadowInvoice
        {
            InvoiceCode = "H-1001",
            InvoiceType = "1",
            InvoiceDate = "2026-11-29T08:00:00Z",
            CustomerCode = "C100",
            TotalAmount = 9_000_000m,
            Items = new[]
            {
                new ShadowInvoiceItem
                {
                    LineIndex = 1,
                    ProductCode = "P100",
                    Quantity = 2m,
                    UnitPrice = 4_500_000m,
                },
            },
            SchemaVersion = "H1-6",
            ImportedAt = T0,
        });

        var batch = HolooInvoiceReviewImporter.PrepareRecentInvoicesForReview(
            shadow,
            new HolooReviewImportOptions(TestStoreId, TestDeviceId),
            now: T0);
        var imported = Assert.Single(batch.ImportedInvoices);

        // Step 1: Hub accepts the imported canonical_invoice_v0 into REVIEW with zero native effects
        var accepted = reviewService.Accept(TestStoreId, imported.CanonicalInvoiceJson);
        Assert.Equal("REVIEW", accepted.Status);
        Assert.Equal(0, hubStore.LoadOperationLog().Count(TestStoreId));

        // Every attention cell must be Hub-resolvable (no dead-end "header/invoice_number")
        var attention = reviewService.ListAttention(imported.ReviewId);
        Assert.DoesNotContain(attention, static cell => cell.Field == "header/invoice_number");
        Assert.Contains(attention, static cell => cell.Field == "customer.phone");

        // Premature issue fails closed before touching operation log or invoices
        var premature = reviewService.Issue(imported.ReviewId, operatorSession.Session);
        Assert.Equal("UNRESOLVED_ATTENTION_CELLS", premature.Status);
        Assert.Equal(0, hubStore.LoadOperationLog().Count(TestStoreId));

        // Step 2: Operator confirms customer phone via Mode-B API and issues cleanly
        var phoneConfirmed = reviewService.SetCustomerPhone(imported.ReviewId, "+989123456789", "operator-holoo");
        Assert.Equal("REVIEW", phoneConfirmed.Status);
        Assert.Empty(reviewService.ListAttention(imported.ReviewId));

        var issued = reviewService.Issue(imported.ReviewId, operatorSession.Session);
        Assert.Equal("ISSUED", issued.Status);
        Assert.Equal(1L, issued.DisplayNumber);
        Assert.NotNull(issued.InvoiceId);

        var native = hubStore.GetInvoice(TestStoreId, issued.InvoiceId!.Value);
        Assert.NotNull(native);
        Assert.Equal(InvoiceStatus.Issued, native!.Status);
        Assert.Equal(1L, native.DisplayNumber);
        Assert.Equal(imported.ConsumedReview.InvoiceId, native.ExternalInvoiceNumber);
        var item = Assert.Single(native.Items);
        Assert.Equal("دریل شارژی مصنوعی", item.Description);
        Assert.Equal(2_000L, item.QuantityMillis);
        Assert.Equal(4_500_000L, item.UnitPriceRials);
        Assert.Equal(9_000_000L, item.LineTotalRials);
        Assert.Equal("holoo:H1-6", issued.Review!.Source.GetProperty("provenance").GetProperty("template_library_id").GetString());

        // Idempotent replay
        var replay = reviewService.Issue(imported.ReviewId, operatorSession.Session);
        Assert.True(replay.IdempotentReplay);
        Assert.Equal(issued.InvoiceId, replay.InvoiceId);
    }

    [Fact]
    public void HolooInvoiceReviewImporter_MissingProductAndPhone_Resolves_Via_ModeB_Correct_And_Issues()
    {
        var clock = new FixedClock(T0);
        using var hubStore = new SqliteHubStore("Data Source=:memory:;Pooling=False", clock: clock);
        var operatorSession = hubStore.IssueOwnerSession(
            TestStoreId, TestDeviceId, TestOwnerId, "holoo-modeb-session-2", T0, T0.AddHours(2));
        var reviewService = new ModeBReviewService(
            hubStore,
            new HubOperationService(hubStore, hubStore, clock, new HubReplicationOptions()),
            clock);

        var shadow = new HolooShadowStore { SchemaVersion = "H1-7" };
        shadow.UpsertInvoice(new ShadowInvoice
        {
            InvoiceCode = "H-1002",
            InvoiceType = "1",
            InvoiceDate = "1405/09/08",
            CustomerCode = null,
            TotalAmount = 750_000m,
            Items = new[]
            {
                new ShadowInvoiceItem
                {
                    LineIndex = 1,
                    ProductCode = "MISSING-ART",
                    Quantity = 1m,
                    UnitPrice = 750_000m,
                },
            },
            SchemaVersion = "H1-7",
            ImportedAt = T0,
        });

        var batch = HolooInvoiceReviewImporter.PrepareRecentInvoicesForReview(
            shadow,
            new HolooReviewImportOptions(TestStoreId, TestDeviceId),
            now: T0);
        var imported = Assert.Single(batch.ImportedInvoices);

        Assert.Equal("REVIEW", reviewService.Accept(TestStoreId, imported.CanonicalInvoiceJson).Status);
        var attention = reviewService.ListAttention(imported.ReviewId);
        Assert.Contains(attention, static c => c.Field == "line_items/0/product_name" && c.Reason == "HOLOO_PRODUCT_NAME_MISSING");
        Assert.Contains(attention, static c => c.Field == "customer.phone" && c.Reason == "OPERATOR_PHONE_REQUIRED");

        var corrected = reviewService.Correct(
            imported.ReviewId,
            "line_items/0/product_name",
            JsonSerializer.SerializeToElement("موتور پمپ اصلاح‌شده"),
            "operator-holoo");
        Assert.Equal("REVIEW", corrected.Status);
        Assert.Equal("REVIEW", reviewService.SetCustomerPhone(imported.ReviewId, "+989120001234", "operator-holoo").Status);

        Assert.Empty(reviewService.ListAttention(imported.ReviewId));
        var issued = reviewService.Issue(imported.ReviewId, operatorSession.Session);
        Assert.Equal("ISSUED", issued.Status);
        var native = hubStore.GetInvoice(TestStoreId, issued.InvoiceId!.Value);
        Assert.NotNull(native);
        Assert.Equal("موتور پمپ اصلاح‌شده", Assert.Single(native!.Items).Description);
    }

    [Fact]
    public void HolooInvoiceReviewImporter_ZeroQuantityLine_Flags_Both_Quantity_And_LineTotal_FailClosed()
    {
        var shadow = new HolooShadowStore { SchemaVersion = "H1-6" };
        shadow.UpsertProduct(new ShadowProduct
        {
            ProductCode = "P-ZERO",
            ProductName = "کالای تست صفر",
            ExplicitSalePrice = 500_000m,
            SchemaVersion = "H1-6",
            ImportedAt = T0,
        });
        shadow.UpsertInvoice(new ShadowInvoice
        {
            InvoiceCode = "H-ZERO",
            InvoiceType = "1",
            InvoiceDate = "2026-11-29T08:00:00Z",
            TotalAmount = 500_000m,
            Items = new[]
            {
                new ShadowInvoiceItem
                {
                    LineIndex = 1,
                    ProductCode = "P-ZERO",
                    Quantity = 0m,
                    UnitPrice = 500_000m,
                },
            },
            SchemaVersion = "H1-6",
            ImportedAt = T0,
        });

        var batch = HolooInvoiceReviewImporter.PrepareRecentInvoicesForReview(
            shadow,
            new HolooReviewImportOptions(TestStoreId, TestDeviceId),
            now: T0);
        var imported = Assert.Single(batch.ImportedInvoices);

        Assert.Contains(imported.AttentionSummaries, static a => a.Contains("line_items/0/quantity_millis", StringComparison.Ordinal));
        Assert.Contains(imported.AttentionSummaries, static a => a.Contains("line_items/0/line_total", StringComparison.Ordinal));
    }

    [Fact]
    public void HolooInvoiceReviewImporter_DiscountedInvoice_Documents_PayableMismatch_Until_AccDiscountRule()
    {
        var clock = new FixedClock(T0);
        using var hubStore = new SqliteHubStore("Data Source=:memory:;Pooling=False", clock: clock);
        var operatorSession = hubStore.IssueOwnerSession(
            TestStoreId, TestDeviceId, TestOwnerId, "holoo-modeb-session-disc", T0, T0.AddHours(2));
        var reviewService = new ModeBReviewService(
            hubStore,
            new HubOperationService(hubStore, hubStore, clock, new HubReplicationOptions()),
            clock);

        var shadow = new HolooShadowStore { SchemaVersion = "H1-6" };
        shadow.UpsertProduct(new ShadowProduct
        {
            ProductCode = "P100",
            ProductName = "کالای با تخفیف",
            ExplicitSalePrice = 4_500_000m,
            SchemaVersion = "H1-6",
            ImportedAt = T0,
        });
        shadow.UpsertInvoice(new ShadowInvoice
        {
            InvoiceCode = "H-DISC",
            InvoiceType = "1",
            InvoiceDate = "2026-11-29T08:00:00Z",
            TotalAmount = 8_500_000m,
            DiscountAmount = 500_000m,
            Items = new[]
            {
                new ShadowInvoiceItem
                {
                    LineIndex = 1,
                    ProductCode = "P100",
                    Quantity = 2m,
                    UnitPrice = 4_500_000m,
                },
            },
            SchemaVersion = "H1-6",
            ImportedAt = T0,
        });

        var imported = Assert.Single(HolooInvoiceReviewImporter.PrepareRecentInvoicesForReview(
            shadow,
            new HolooReviewImportOptions(TestStoreId, TestDeviceId),
            now: T0).ImportedInvoices);

        Assert.Equal("REVIEW", reviewService.Accept(TestStoreId, imported.CanonicalInvoiceJson).Status);
        // summary.discount_lines holds -500_000 while TryComputePayable (ACC-0) checks line_total + extra_amounts
        Assert.Equal(-500_000L, imported.ConsumedReview.Source.GetProperty("summary").GetProperty("discount_lines")[0].GetProperty("amount").GetInt64());
        Assert.Equal("REVIEW", reviewService.SetCustomerPhone(imported.ReviewId, "+989123456789", "operator-holoo").Status);
        Assert.Equal("REVIEW", reviewService.Correct(imported.ReviewId, "summary/payable", JsonSerializer.SerializeToElement(8_500_000L), "operator-holoo").Status);

        var issueResult = reviewService.Issue(imported.ReviewId, operatorSession.Session);
        Assert.Equal("PAYABLE_SUM_MISMATCH", issueResult.Status);
        Assert.Equal(0, hubStore.LoadOperationLog().Count(TestStoreId));
    }

    [Fact]
    public void HolooProductCatalogExporter_Registers_In_HubProductCatalogService_With_UnconfirmedStock()
    {
        var clock = new FixedClock(T0);
        using var hubStore = new SqliteHubStore("Data Source=:memory:;Pooling=False", clock: clock);
        var catalog = new HubProductCatalogService(hubStore);
        Assert.Equal("CREATED", catalog.CreateProductGroup(TestStoreId, TestDeviceId, "grp-01", "01", null, "تجهیزات"));

        var shadow = new HolooShadowStore { SchemaVersion = "H1-6" };
        shadow.UpsertProduct(new ShadowProduct
        {
            ProductCode = "P-BUYONLY",
            ProductName = "شیر برقی مصنوعی",
            BuyPrice = 400_000m,
            ExplicitSalePrice = null,
            LastSoldPrice = null,
            HolooVisibleStock = 25m,
            MainGroupCode = "01",
            MainGroupName = "تجهیزات",
            UnitName = "عدد",
            StockUnverified = true,
            SchemaVersion = "H1-6",
            ImportedAt = T0,
        });
        shadow.UpsertProduct(new ShadowProduct
        {
            ProductCode = "P-VERIFIED",
            ProductName = "پمپ تأییدشده مصنوعی",
            BuyPrice = 1_000_000m,
            ExplicitSalePrice = 1_350_000m,
            HolooVisibleStock = 30m,
            MainGroupCode = "01",
            MainGroupName = "تجهیزات",
            StockUnverified = true,
            SchemaVersion = "H1-6",
            ImportedAt = T0,
        });
        shadow.ConfirmProductStock("P-VERIFIED", 18m, "مجید", T0);

        var exported = HolooProductCatalogExporter.ExportProducts(shadow);
        foreach (var entry in exported)
        {
            var reg = catalog.Register(TestStoreId, TestDeviceId, $"holoo-prod:{entry.SourceProductCode}", entry.RegistrationInput);
            Assert.Equal(ProductRegistrationStatus.Created, reg.Status);
        }

        var page = catalog.List(TestStoreId);
        Assert.Equal(2, page.TotalCount);

        var buyOnlyView = page.Items.Single(static v => v.Product.ProductId == "holoo-P-BUYONLY");
        Assert.Equal(0L, buyOnlyView.StockMillis);
        Assert.Equal(0L, buyOnlyView.Product.UnitPriceRials);
        Assert.Equal(400_000L, buyOnlyView.Product.PurchasePriceRials);
        Assert.Equal("01", buyOnlyView.Product.GroupId);
        Assert.Contains("UNCONFIRMED_STOCK", buyOnlyView.Product.Specification ?? string.Empty);
        Assert.Contains(buyOnlyView.OperatorFields, static f => f.Key == "stock_status" && f.Value == "unconfirmed");
        Assert.Contains(buyOnlyView.OperatorFields, static f => f.Key == "holoo_visible_stock" && f.Value == "25");

        var verifiedView = page.Items.Single(static v => v.Product.ProductId == "holoo-P-VERIFIED");
        Assert.Equal(18_000L, verifiedView.StockMillis);
        Assert.Equal(1_350_000L, verifiedView.Product.UnitPriceRials);
        Assert.Contains(verifiedView.OperatorFields, static f => f.Key == "stock_status" && f.Value == "confirmed");
    }

    private sealed class FixedClock(DateTimeOffset utcNow) : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = utcNow;
    }
}
