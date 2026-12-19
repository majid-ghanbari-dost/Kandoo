using System.Net;
using Kandoo.Hub;
using Xunit;

namespace Kandoo.Hub.Tests;

/// <summary>
/// M-047 (Task 2) — draft creation HTTP 500 matrix against the real Hub (WebApplicationFactory
/// pipeline + real SQLite store). Cases:
///   1. draft WITH a customer number            → succeeds (200 SUCCEEDED);
///   2. draft WITHOUT a number and WITHOUT the  → explicit 400 VALIDATION_ERROR (stays);
///      customer_phone_declined flag
///   3. item add with a product id that does NOT → where that lands today: 404 REJECTED /
///      exist (items endpoint)                     PRODUCT_NOT_FOUND (NOT a 500);
///   4. quantity/price edge (checked overflow)   → explicit 400 VALIDATION_ERROR (stays);
///   5. item add on an ISSUED invoice (the       → 500 with JSON code UNHANDLED_ERROR and the
///      EnsureMutable invariant evidenced in the    exception logged to the Hub operational log
///      46eea75 crash capture)                      (type + message + first stack lines);
///   6. demo re-seed on an already-seeded root    → the 46eea75 captured crash: the deterministic
///      (DemoDataSeeder.Seed ×2)                     demo draft replays, GetInvoice returns the
///                                                    already-ISSUED invoice and ChangeCustomer
///                                                    hit Invoice.EnsureMutable and killed the
///                                                    process at startup. Re-seed must be a no-op.
/// </summary>
public sealed class M047DraftCreationTests : IDisposable
{
    private readonly HubApiFactory _factory = new();
    private readonly HubApiClient _api;
    private readonly string _logDirectory;

    public M047DraftCreationTests()
    {
        _api = new HubApiClient(_factory);
        _logDirectory = _factory.LogDirectory;
    }

    public void Dispose()
    {
        _api.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task M047_Case1_DraftWithCustomerNumber_Succeeds()
    {
        var storeId = Guid.NewGuid();
        var owner = await _api.Owner(storeId, Guid.NewGuid(), Guid.NewGuid());
        var device = await _api.Pair(owner, storeId, Guid.NewGuid());

        var draft = await _api.Post($"/v1/stores/{storeId:D}/invoices/drafts", new
        {
            operation_id = "m047-with-number",
            service_type = "SALE",
            customer_phone = "+989120000101"
        }, device.Session.Token);

        Assert.Equal(HttpStatusCode.OK, draft.StatusCode);
        Assert.Equal("SUCCEEDED", draft.Body.GetProperty("status").GetString());
        Assert.True(draft.Body.GetProperty("response").GetProperty("invoice")
            .GetProperty("invoice_id").GetGuid() != Guid.Empty);
    }

    [Fact]
    public async Task M047_Case2_DraftWithoutNumber_WithoutDeclinedFlag_Stays400ValidationError()
    {
        var storeId = Guid.NewGuid();
        var owner = await _api.Owner(storeId, Guid.NewGuid(), Guid.NewGuid());
        var device = await _api.Pair(owner, storeId, Guid.NewGuid());

        var rejected = await _api.Post($"/v1/stores/{storeId:D}/invoices/drafts", new
        {
            operation_id = "m047-no-number-no-flag",
            service_type = "SALE"
        }, device.Session.Token);

        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        Assert.Equal("VALIDATION_ERROR", rejected.Body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task M047_Case3_ItemAddWithNonexistentProductId_LandsAs404ProductNotFound()
    {
        var storeId = Guid.NewGuid();
        var owner = await _api.Owner(storeId, Guid.NewGuid(), Guid.NewGuid());
        var device = await _api.Pair(owner, storeId, Guid.NewGuid());

        var draft = await _api.Post($"/v1/stores/{storeId:D}/invoices/drafts", new
        {
            operation_id = "m047-missing-product-draft",
            service_type = "SALE",
            customer_phone = "+989120000102"
        }, device.Session.Token);
        Assert.Equal(HttpStatusCode.OK, draft.StatusCode);
        var invoiceId = draft.Body.GetProperty("response").GetProperty("invoice")
            .GetProperty("invoice_id").GetGuid();

        var item = await _api.Post($"/v1/stores/{storeId:D}/invoices/{invoiceId:D}/items", new
        {
            operation_id = "m047-missing-product-item",
            service_type = "SALE",
            description = "آیتم",
            quantity_millis = 1_000,
            unit_price_rials = 1_000,
            product_id = "m047-product-that-does-not-exist"
        }, device.Session.Token);

        // Today's landing place: a durable REJECTED reply via the domain path — NOT a 500.
        Assert.Equal(HttpStatusCode.NotFound, item.StatusCode);
        Assert.Equal("PRODUCT_NOT_FOUND", item.Body.GetProperty("status").GetString());
        Assert.Equal("REJECTED", item.Body.GetProperty("result_status").GetString());
    }

    [Fact]
    public async Task M047_Case4_QuantityPriceEdge_Stays400ValidationError()
    {
        var storeId = Guid.NewGuid();
        var owner = await _api.Owner(storeId, Guid.NewGuid(), Guid.NewGuid());
        var device = await _api.Pair(owner, storeId, Guid.NewGuid());

        var draft = await _api.Post($"/v1/stores/{storeId:D}/invoices/drafts", new
        {
            operation_id = "m047-overflow-draft",
            service_type = "SALE",
            customer_phone = "+989120000103"
        }, device.Session.Token);
        Assert.Equal(HttpStatusCode.OK, draft.StatusCode);
        var invoiceId = draft.Body.GetProperty("response").GetProperty("invoice")
            .GetProperty("invoice_id").GetGuid();

        // checked(quantity * price) overflows Int64 → the endpoint answers 400 VALIDATION_ERROR.
        var overflow = await _api.Post($"/v1/stores/{storeId:D}/invoices/{invoiceId:D}/items", new
        {
            operation_id = "m047-overflow-item",
            service_type = "SALE",
            description = "آیتم",
            quantity_millis = long.MaxValue,
            unit_price_rials = 1_000
        }, device.Session.Token);
        Assert.Equal(HttpStatusCode.BadRequest, overflow.StatusCode);
        Assert.Equal("VALIDATION_ERROR", overflow.Body.GetProperty("code").GetString());

        // Non-integral Rial line total (scaled % 1000 != 0) → also 400 VALIDATION_ERROR.
        var fractional = await _api.Post($"/v1/stores/{storeId:D}/invoices/{invoiceId:D}/items", new
        {
            operation_id = "m047-fractional-item",
            service_type = "SALE",
            description = "آیتم",
            quantity_millis = 1_500,
            unit_price_rials = 3_333
        }, device.Session.Token);
        Assert.Equal(HttpStatusCode.BadRequest, fractional.StatusCode);
        Assert.Equal("VALIDATION_ERROR", fractional.Body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task M047_Case5_ItemAddOnIssuedInvoice_ReturnsUnhandledErrorJsonAndLogs()
    {
        var storeId = Guid.NewGuid();
        var owner = await _api.Owner(storeId, Guid.NewGuid(), Guid.NewGuid());
        var device = await _api.Pair(owner, storeId, Guid.NewGuid());

        var draft = await _api.Post($"/v1/stores/{storeId:D}/invoices/drafts", new
        {
            operation_id = "m047-issued-draft",
            service_type = "SALE",
            customer_phone = "+989120000104"
        }, device.Session.Token);
        Assert.Equal(HttpStatusCode.OK, draft.StatusCode);
        var invoiceId = draft.Body.GetProperty("response").GetProperty("invoice")
            .GetProperty("invoice_id").GetGuid();

        var item = await _api.Post($"/v1/stores/{storeId:D}/invoices/{invoiceId:D}/items", new
        {
            operation_id = "m047-issued-item",
            service_type = "SALE",
            description = "یک قلم",
            quantity_millis = 1_000,
            unit_price_rials = 2_000
        }, device.Session.Token);
        Assert.Equal(HttpStatusCode.OK, item.StatusCode);

        var issue = await _api.Post($"/v1/stores/{storeId:D}/invoices/{invoiceId:D}/issue", new
        {
            operation_id = "m047-issued-issue",
            service_type = "SALE"
        }, device.Session.Token);
        Assert.Equal(HttpStatusCode.OK, issue.StatusCode);
        Assert.Equal("SUCCEEDED", issue.Body.GetProperty("status").GetString());

        // The issued invoice is immutable → Invoice.AddItem hits Invoice.EnsureMutable, which
        // throws InvalidOperationException. Today that escapes the minimal-API handler as a bare
        // 500 with an EMPTY body and an empty Hub log. After the M-047 wiring the client gets a
        // JSON body with the stable code UNHANDLED_ERROR (no stack) and the Hub operational log
        // carries the exception type + message + first stack lines.
        var itemOnIssued = await _api.Post($"/v1/stores/{storeId:D}/invoices/{invoiceId:D}/items", new
        {
            operation_id = "m047-issued-item-2",
            service_type = "SALE",
            description = "یک قلم دیگر",
            quantity_millis = 1_000,
            unit_price_rials = 2_000
        }, device.Session.Token);

        Assert.Equal(HttpStatusCode.InternalServerError, itemOnIssued.StatusCode);
        Assert.Equal("UNHANDLED_ERROR", itemOnIssued.Body.GetProperty("code").GetString());
        Assert.DoesNotContain("EnsureMutable", itemOnIssued.Body.GetRawText(), StringComparison.Ordinal);
        Assert.DoesNotContain("at Kandoo", itemOnIssued.Body.GetRawText(), StringComparison.Ordinal);

        var logFile = Directory.GetFiles(_logDirectory, "hub-*.log")
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault();
        Assert.NotNull(logFile);
        var logText = File.ReadAllText(logFile);
        Assert.Contains("INVOICE_UNHANDLED", logText, StringComparison.Ordinal);
        Assert.Contains("InvalidOperationException", logText, StringComparison.Ordinal);
        Assert.Contains("Issued or retired invoice content is immutable.", logText, StringComparison.Ordinal);
    }

    [Fact]
    public void M047_Case6_DemoReseed_OnAlreadyIssuedInvoices_DoesNotThrow()
    {
        // The 46eea75 captured crash (2026-12-19 CI evidence, arena/bfef2183-kandoo):
        // InvalidOperationException("Issued or retired invoice content is immutable.") at
        // Invoice.EnsureMutable ← Invoice.ChangeCustomer ← DemoDataSeeder.SeedCustomersAndInvoices
        // ← Seed() ← Program.<Main>. On a re-seed the deterministic demo draft OPERATION replays
        // (Succeeded or Replayed are both accepted), GetInvoice returns the invoice the PREVIOUS
        // run issued, and the unconditional ChangeCustomer hits the immutability invariant.
        var directory = Path.Combine(Path.GetTempPath(), "kandoo-m047-reseed-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var connectionString = $"Data Source={Path.Combine(directory, "hub.db")};Pooling=False";
            using var store = new SqliteHubStore(connectionString);
            var catalog = new HubProductCatalogService(store);
            var storeId = Guid.Parse("01010101-0101-0101-0101-010101010101");
            var deviceId = Guid.Parse("02020202-0202-0202-0202-020202020202");
            var seeder = new DemoDataSeeder(store, catalog, storeId, deviceId, new ManualHubClock());

            seeder.Seed();   // first run: seeds products, customers, drafts, issues
            var exception = Record.Exception(() => seeder.Seed());  // second run: the captured crash
            Assert.Null(exception);

            var issued = store.LoadInvoiceService().Count;
            Assert.Equal(12, issued);
        }
        finally
        {
            try { Directory.Delete(directory, recursive: true); } catch (IOException) { }
        }
    }
}
