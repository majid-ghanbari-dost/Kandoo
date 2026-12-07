using System.Net;
using System.Text.Json;
using Kandoo.Core;
using Xunit;

namespace Kandoo.Hub.Tests;

/// <summary>
/// M-028 §3 (product identity), §5 (soft delete), §7 (stock reason) and §8 (group management) at the
/// HTTP boundary, against PRODUCT-LOGIC §4 (products) and §10 (same logic on every platform).
/// </summary>
public sealed class M028ProductRulesTests : IDisposable
{
    private readonly HubApiFactory _factory = new();
    private readonly HubApiClient _api;

    public M028ProductRulesTests()
    {
        _api = new HubApiClient(_factory);
    }

    public void Dispose()
    {
        _api.Dispose();
        _factory.Dispose();
    }

    private async Task<(Guid StoreId, TestSession Owner, TestSession Session)> PairedStoreAsync(
        string level = "OPERATOR")
    {
        var storeId = Guid.NewGuid();
        var owner = await _api.Owner(storeId, Guid.NewGuid(), Guid.NewGuid());
        var session = await PairDeviceAsync(owner, storeId, level);
        return (storeId, owner, session);
    }

    /// <summary>Pairs one more device in an existing store with the level the test needs.</summary>
    private async Task<TestSession> PairDeviceAsync(TestSession owner, Guid storeId, string level)
    {
        var grant = await _api.IssueGrant(owner, storeId, "COMPANION", level);
        Assert.Equal("PAIRING_QR_ISSUED", grant.Body.GetProperty("status").GetString());
        var qr = grant.Body.GetProperty("qr");
        var consume = await _api.Consume(
            qr.GetProperty("pairing_id").GetString()!,
            qr.GetProperty("nonce").GetString()!,
            Guid.NewGuid(),
            "Counter");
        Assert.Equal("DEVICE_PAIRED", consume.Body.GetProperty("status").GetString());
        return new TestSession(
            consume.Body.GetProperty("session_token").GetString()!,
            consume.Body.GetProperty("session").GetProperty("session_id").GetString()!,
            consume.Body.GetProperty("device").GetProperty("device_id").GetGuid(),
            null);
    }

    private Task<ApiResponse> CreateProductAsync(Guid storeId, TestSession session, object body) =>
        _api.Post($"/v1/stores/{storeId:D}/products", body, session.Token);

    [Fact]
    public async Task DifferentColourOrTypeIsADifferentProduct_AndAnExactDuplicateIsRejected()
    {
        var (storeId, _, session) = await PairedStoreAsync();

        var green = await CreateProductAsync(storeId, session, new
        {
            operation_id = "m028-green",
            name = "بادکنک کرومی",
            type = "بادکنک",
            color = "سبز",
            unit_price_rials = 250_000,
            initial_stock_millis = 5_000
        });
        Assert.Equal(HttpStatusCode.OK, green.StatusCode);
        Assert.Equal("CREATED", green.Body.GetProperty("status").GetString());
        var greenId = green.Body.GetProperty("product").GetProperty("product_id").GetString()!;

        // The reported defect: a different colour used to be blocked as a near duplicate.
        var blue = await CreateProductAsync(storeId, session, new
        {
            operation_id = "m028-blue",
            name = "بادکنک کرومی",
            type = "بادکنک",
            color = "آبی",
            unit_price_rials = 260_000,
            initial_stock_millis = 5_000
        });
        Assert.Equal(HttpStatusCode.OK, blue.StatusCode);
        Assert.Equal("CREATED", blue.Body.GetProperty("status").GetString());

        // A different custom-field value is also a different product.
        var withField = await CreateProductAsync(storeId, session, new
        {
            operation_id = "m028-green-field",
            name = "بادکنک کرومی",
            type = "بادکنک",
            color = "سبز",
            unit_price_rials = 250_000,
            initial_stock_millis = 5_000,
            operator_fields = new[] { new { key = "اندازه", value = "بزرگ" } }
        });
        Assert.Equal(HttpStatusCode.OK, withField.StatusCode);

        // The same identity, written with the Arabic kaf and Persian digits, is the duplicate.
        var duplicate = await CreateProductAsync(storeId, session, new
        {
            operation_id = "m028-green-again",
            name = "  بادكنك كرومي  ",
            type = "بادکنک",
            color = "سبز",
            unit_price_rials = 999_000,
            initial_stock_millis = 1_000
        });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("EXACT_DUPLICATE", duplicate.Body.GetProperty("status").GetString());
        // The existing product is named, so the app can open it for editing.
        Assert.Equal(greenId, duplicate.Body.GetProperty("candidate_product_id").GetString());

        var listed = await _api.Get($"/v1/stores/{storeId:D}/products", session.Token);
        Assert.Equal(3, listed.Body.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task BarcodeIsUniqueOnItsOwn()
    {
        var (storeId, _, session) = await PairedStoreAsync();

        var first = await CreateProductAsync(storeId, session, new
        {
            operation_id = "m028-bc-1",
            name = "شمع صورتی",
            unit_price_rials = 120_000,
            initial_stock_millis = 0,
            barcode = "6260101234567"
        });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var clash = await CreateProductAsync(storeId, session, new
        {
            operation_id = "m028-bc-2",
            name = "شمع آبی",
            unit_price_rials = 120_000,
            initial_stock_millis = 0,
            barcode = "6260101234567"
        });
        Assert.Equal(HttpStatusCode.Conflict, clash.StatusCode);
        Assert.Equal("DUPLICATE_BARCODE", clash.Body.GetProperty("status").GetString());
    }

    [Fact]
    public async Task DigitTagIsUniqueOnItsOwn()
    {
        var (storeId, _, session) = await PairedStoreAsync();

        var first = await CreateProductAsync(storeId, session, new
        {
            operation_id = "m028-tag-1",
            name = "ریسه نوری",
            unit_price_rials = 90_000,
            initial_stock_millis = 0,
            product_tag_number = 77
        });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var clash = await CreateProductAsync(storeId, session, new
        {
            operation_id = "m028-tag-2",
            name = "ریسه نوری طلایی",
            unit_price_rials = 95_000,
            initial_stock_millis = 0,
            product_tag_number = 77
        });
        Assert.Equal(HttpStatusCode.Conflict, clash.StatusCode);
        Assert.Equal("DUPLICATE_PRODUCT_TAG", clash.Body.GetProperty("status").GetString());
    }

    [Fact]
    public async Task EditRejectsTheSameIdentityAndAcceptsAVariant()
    {
        var (storeId, _, session) = await PairedStoreAsync();

        var green = await CreateProductAsync(storeId, session, new
        {
            operation_id = "m028-e-green",
            name = "بادکنک کرومی",
            color = "سبز",
            unit_price_rials = 250_000,
            initial_stock_millis = 0
        });
        var blue = await CreateProductAsync(storeId, session, new
        {
            operation_id = "m028-e-blue",
            name = "بادکنک کرومی",
            color = "آبی",
            unit_price_rials = 250_000,
            initial_stock_millis = 0
        });
        var blueId = blue.Body.GetProperty("product").GetProperty("product_id").GetString()!;
        Assert.Equal(HttpStatusCode.OK, green.StatusCode);

        var duplicate = await _api.Patch($"/v1/stores/{storeId:D}/products/{blueId}", new
        {
            operation_id = "m028-e-dup",
            base_version = 1,
            payload = new { color = "سبز" }
        }, session.Token);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("PRODUCT_NAME_CONFLICT", duplicate.Body.GetProperty("status").GetString());

        // A variant stays allowed: recolour to a colour nobody uses.
        var variant = await _api.Patch($"/v1/stores/{storeId:D}/products/{blueId}", new
        {
            operation_id = "m028-e-variant",
            base_version = 1,
            payload = new { color = "قرمز" }
        }, session.Token);
        Assert.Equal(HttpStatusCode.OK, variant.StatusCode);
        Assert.Equal("SUCCEEDED", variant.Body.GetProperty("status").GetString());
    }

    [Fact]
    public async Task SoftDeleteHidesTheProduct_KeepsHistory_AndRefusesASeller()
    {
        var (storeId, owner, session) = await PairedStoreAsync();
        // Same store, one more device paired at the SELLER level: the refusal must be the level.
        var sellerSession = await PairDeviceAsync(owner, storeId, "SELLER");

        var created = await CreateProductAsync(storeId, session, new
        {
            operation_id = "m028-del-create",
            name = "بادکنک حذفی",
            unit_price_rials = 100_000,
            initial_stock_millis = 3_000
        });
        var productId = created.Body.GetProperty("product").GetProperty("product_id").GetString()!;

        var refused = await _api.Post($"/v1/stores/{storeId:D}/products/{productId}/retire", new
        {
            operation_id = "m028-del-seller",
            base_version = 1
        }, sellerSession.Token);
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.Equal("INSUFFICIENT_LEVEL", refused.Body.GetProperty("code").GetString());

        var retired = await _api.Post($"/v1/stores/{storeId:D}/products/{productId}/retire", new
        {
            operation_id = "m028-del-1",
            base_version = 1
        }, session.Token);
        Assert.Equal(HttpStatusCode.OK, retired.StatusCode);
        Assert.Equal("RETIRED", retired.Body.GetProperty("status").GetString());

        var live = await _api.Get($"/v1/stores/{storeId:D}/products", session.Token);
        Assert.Empty(live.Body.GetProperty("items").EnumerateArray());

        // Soft, not gone: the row and its stock events are still there for old invoices.
        var withRetired = await _api.Get($"/v1/stores/{storeId:D}/products?include_retired=true", session.Token);
        var row = Assert.Single(withRetired.Body.GetProperty("items").EnumerateArray());
        Assert.False(row.GetProperty("is_active").GetBoolean());
        Assert.Equal(3_000, _factory.Store.LoadInventoryLedger().StockMillis(storeId, productId));
    }

    [Fact]
    public async Task StockEditCarriesAnOptionalReason_AndNeverDemandsOne()
    {
        var (storeId, _, session) = await PairedStoreAsync();

        var created = await CreateProductAsync(storeId, session, new
        {
            operation_id = "m028-stock-create",
            name = "کالای شمارش",
            unit_price_rials = 50_000,
            initial_stock_millis = 2_000
        });
        var productId = created.Body.GetProperty("product").GetProperty("product_id").GetString()!;

        // No reason at all: the edit still goes through and is recorded as a manual edit.
        var noReason = await _api.Patch($"/v1/stores/{storeId:D}/products/{productId}", new
        {
            operation_id = "m028-stock-1",
            base_version = 1,
            payload = new { stock_millis = 5_000 }
        }, session.Token);
        Assert.Equal(HttpStatusCode.OK, noReason.StatusCode);
        var manual = _factory.Store.LoadInventoryLedger().Events.Last();
        Assert.Equal(3_000, manual.QuantityDeltaMillis);
        Assert.Equal(StockEditReasons.ManualEdit, manual.Reason);

        // An optional quick choice is stored as the source.
        var counted = await _api.Patch($"/v1/stores/{storeId:D}/products/{productId}", new
        {
            operation_id = "m028-stock-2",
            base_version = 2,
            payload = new { stock_millis = 4_000, stock_reason = StockEditReasons.Count }
        }, session.Token);
        Assert.Equal(HttpStatusCode.OK, counted.StatusCode);
        var count = _factory.Store.LoadInventoryLedger().Events.Last();
        Assert.Equal(StockEditReasons.Count, count.Reason);

        var bad = await _api.Patch($"/v1/stores/{storeId:D}/products/{productId}", new
        {
            operation_id = "m028-stock-3",
            base_version = 3,
            payload = new { stock_millis = 1_000, stock_reason = "WHATEVER" }
        }, session.Token);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact]
    public async Task GroupManagementRenamesDeletesAndReportsAffectedProducts()
    {
        var (storeId, _, session) = await PairedStoreAsync();

        foreach (var (operationId, groupId, parent, name) in new[]
                 {
                     ("m028-g-root", "G-ROOT", (string?)null, "بادکنک"),
                     ("m028-g-sub", "G-SUB", (string?)"G-ROOT", "کرومی")
                 })
        {
            var created = await _api.Post($"/v1/stores/{storeId:D}/product-groups", new
            {
                operation_id = operationId,
                group_id = groupId,
                parent_group_id = parent,
                name
            }, session.Token);
            Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        }

        var product = await CreateProductAsync(storeId, session, new
        {
            operation_id = "m028-g-product",
            name = "بادکنک کرومی سبز",
            color = "سبز",
            unit_price_rials = 250_000,
            initial_stock_millis = 0,
            group_id = "G-SUB"
        });
        Assert.Equal(HttpStatusCode.OK, product.StatusCode);

        var listed = await _api.Get($"/v1/stores/{storeId:D}/product-groups", session.Token);
        var groups = listed.Body.GetProperty("groups").EnumerateArray().ToArray();
        Assert.Equal(1, groups.Single(group => group.GetProperty("group_id").GetString() == "G-SUB")
            .GetProperty("product_count").GetInt32());

        // Rename keeps the level; a duplicate name at the same level is refused.
        var renamed = await _api.Patch($"/v1/stores/{storeId:D}/product-groups/G-SUB", new
        {
            operation_id = "m028-g-rename",
            name = "کروم"
        }, session.Token);
        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
        Assert.Equal("RENAMED", renamed.Body.GetProperty("status").GetString());

        // A second root group, then a rename onto the same name with an Arabic kaf: the M-026
        // normalisation catches it before the database sees two «بادکنک» groups.
        var sibling = await _api.Post($"/v1/stores/{storeId:D}/product-groups", new
        {
            operation_id = "m028-g-root-2",
            group_id = "G-WAX",
            name = "شمع"
        }, session.Token);
        Assert.Equal(HttpStatusCode.OK, sibling.StatusCode);

        var duplicateName = await _api.Patch($"/v1/stores/{storeId:D}/product-groups/G-WAX", new
        {
            operation_id = "m028-g-rename-dup",
            name = "بادكنك" // Arabic kaf and a rounding space: the same root name after normalisation
        }, session.Token);
        Assert.Equal(HttpStatusCode.Conflict, duplicateName.StatusCode);
        Assert.Equal("DUPLICATE_GROUP_NAME", duplicateName.Body.GetProperty("code").GetString());

        // Renaming a group to its own name stays allowed (it is not a sibling clash).
        var selfRename = await _api.Patch($"/v1/stores/{storeId:D}/product-groups/G-ROOT", new
        {
            operation_id = "m028-g-rename-self",
            name = " بادكنك "
        }, session.Token);
        Assert.Equal(HttpStatusCode.OK, selfRename.StatusCode);

        // Deleting the SUBGROUP keeps the product inside its group.
        var deleteSub = await _api.Post($"/v1/stores/{storeId:D}/product-groups/G-SUB/delete", new
        {
            operation_id = "m028-g-del-sub"
        }, session.Token);
        Assert.Equal(HttpStatusCode.OK, deleteSub.StatusCode);
        Assert.Equal(1, deleteSub.Body.GetProperty("affected_products").GetInt32());
        var afterSub = await _api.Get($"/v1/stores/{storeId:D}/products", session.Token);
        Assert.Equal("G-ROOT", Assert.Single(afterSub.Body.GetProperty("items").EnumerateArray())
            .GetProperty("group_id").GetString());

        // Deleting the GROUP clears the group entirely.
        var deleteRoot = await _api.Post($"/v1/stores/{storeId:D}/product-groups/G-ROOT/delete", new
        {
            operation_id = "m028-g-del-root"
        }, session.Token);
        Assert.Equal(HttpStatusCode.OK, deleteRoot.StatusCode);
        Assert.Equal(1, deleteRoot.Body.GetProperty("affected_products").GetInt32());
        var afterRoot = await _api.Get($"/v1/stores/{storeId:D}/products", session.Token);
        Assert.Equal(JsonValueKind.Null, Assert.Single(afterRoot.Body.GetProperty("items").EnumerateArray())
            .GetProperty("group_id").ValueKind);
    }
}
