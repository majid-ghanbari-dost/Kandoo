using System.Net;
using System.Text.Json;
using Xunit;

namespace Kandoo.Hub.Tests;

/// <summary>
/// M-024 §5 (PRODUCT-LOGIC §4): the group and subgroup must be saved on product create and edit
/// through the Hub, must come back from GET /products, and «+ گروه» must persist a new group.
/// M-026 §1 keeps the same contract for the new two-button flow.
/// </summary>
public sealed class M024ProductGroupApiTests : IDisposable
{
    private readonly HubApiFactory _factory = new();
    private readonly HubApiClient _api;

    public M024ProductGroupApiTests()
    {
        _api = new HubApiClient(_factory);
    }

    public void Dispose()
    {
        _api.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task CreateGroupEndpointPersistsRootAndSubgroupWithParentLink()
    {
        var storeId = Guid.NewGuid();
        var owner = await _api.Owner(storeId, Guid.NewGuid(), Guid.NewGuid());
        var paired = await _api.Pair(owner, storeId, Guid.NewGuid());

        var root = await _api.Post($"/v1/stores/{storeId:D}/product-groups", new
        {
            operation_id = "m024-g1",
            group_id = "GRP-BADKONAK",
            name = "بادکنک"
        }, paired.Session.Token);
        Assert.Equal(HttpStatusCode.OK, root.StatusCode);
        Assert.Equal("CREATED", root.Body.GetProperty("status").GetString());

        var child = await _api.Post($"/v1/stores/{storeId:D}/product-groups", new
        {
            operation_id = "m024-g2",
            group_id = "GRP-BADKONAK-KROM",
            parent_group_id = "GRP-BADKONAK",
            name = "کرومی"
        }, paired.Session.Token);
        Assert.Equal(HttpStatusCode.OK, child.StatusCode);

        var listed = await _api.Get($"/v1/stores/{storeId:D}/product-groups", paired.Session.Token);
        Assert.Equal(HttpStatusCode.OK, listed.StatusCode);
        var groups = listed.Body.GetProperty("groups").EnumerateArray().ToArray();
        Assert.Equal(2, groups.Length);
        var rootRow = groups.Single(group => group.GetProperty("group_id").GetString() == "GRP-BADKONAK");
        Assert.Equal(JsonValueKind.Null, rootRow.GetProperty("parent_group_id").ValueKind);
        Assert.Equal("بادکنک", rootRow.GetProperty("name").GetString());
        var childRow = groups.Single(group => group.GetProperty("group_id").GetString() == "GRP-BADKONAK-KROM");
        Assert.Equal("GRP-BADKONAK", childRow.GetProperty("parent_group_id").GetString());
        Assert.Equal("کرومی", childRow.GetProperty("name").GetString());
    }

    [Fact]
    public async Task ProductCreateKeepsTheGroupAndTheProductsListReturnsIt()
    {
        var storeId = Guid.NewGuid();
        var owner = await _api.Owner(storeId, Guid.NewGuid(), Guid.NewGuid());
        var paired = await _api.Pair(owner, storeId, Guid.NewGuid());

        await _api.Post($"/v1/stores/{storeId:D}/product-groups", new
        {
            operation_id = "m024-g1",
            group_id = "GRP-BADKONAK",
            name = "بادکنک"
        }, paired.Session.Token);
        await _api.Post($"/v1/stores/{storeId:D}/product-groups", new
        {
            operation_id = "m024-g2",
            group_id = "GRP-BADKONAK-KROM",
            parent_group_id = "GRP-BADKONAK",
            name = "کرومی"
        }, paired.Session.Token);

        var created = await _api.Post($"/v1/stores/{storeId:D}/products", new
        {
            operation_id = "m024-product-1",
            name = "بادکنک کرومی سبز",
            unit_price_rials = 250_000,
            initial_stock_millis = 10_000,
            group_id = "GRP-BADKONAK-KROM"
        }, paired.Session.Token);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        Assert.Equal("CREATED", created.Body.GetProperty("status").GetString());
        Assert.Equal(
            "GRP-BADKONAK-KROM",
            created.Body.GetProperty("product").GetProperty("group_id").GetString());

        var listed = await _api.Get($"/v1/stores/{storeId:D}/products", paired.Session.Token);
        Assert.Equal(HttpStatusCode.OK, listed.StatusCode);
        var item = Assert.Single(listed.Body.GetProperty("items").EnumerateArray());
        Assert.Equal("GRP-BADKONAK-KROM", item.GetProperty("group_id").GetString());

        var filtered = await _api.Get(
            $"/v1/stores/{storeId:D}/products?group_id=GRP-BADKONAK-KROM", paired.Session.Token);
        Assert.Single(filtered.Body.GetProperty("items").EnumerateArray());
        var wrongGroup = await _api.Get(
            $"/v1/stores/{storeId:D}/products?group_id=GRP-BADKONAK", paired.Session.Token);
        Assert.Empty(wrongGroup.Body.GetProperty("items").EnumerateArray());

        var unknownGroup = await _api.Post($"/v1/stores/{storeId:D}/products", new
        {
            operation_id = "m024-product-2",
            name = "بادکنک بدون گروه",
            unit_price_rials = 1_000,
            initial_stock_millis = 0,
            group_id = "GRP-MISSING"
        }, paired.Session.Token);
        Assert.Equal(HttpStatusCode.Conflict, unknownGroup.StatusCode);
        Assert.Equal("UNKNOWN_GROUP", unknownGroup.Body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task ProductEditMovesTheProductBetweenGroupsAndRejectsAnUnknownGroup()
    {
        var storeId = Guid.NewGuid();
        var owner = await _api.Owner(storeId, Guid.NewGuid(), Guid.NewGuid());
        var paired = await _api.Pair(owner, storeId, Guid.NewGuid());

        foreach (var (operationId, groupId, name) in new[]
                 {
                     ("m024-g1", "GRP-A", "گروه الف"),
                     ("m024-g2", "GRP-B", "گروه ب")
                 })
        {
            var group = await _api.Post($"/v1/stores/{storeId:D}/product-groups", new
            {
                operation_id = operationId,
                group_id = groupId,
                name
            }, paired.Session.Token);
            Assert.Equal(HttpStatusCode.OK, group.StatusCode);
        }

        var created = await _api.Post($"/v1/stores/{storeId:D}/products", new
        {
            operation_id = "m024-edit-product",
            name = "کالای آزمون گروه",
            unit_price_rials = 100_000,
            initial_stock_millis = 0,
            group_id = "GRP-A"
        }, paired.Session.Token);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var productId = created.Body.GetProperty("product").GetProperty("product_id").GetString()!;

        var moved = await _api.Patch($"/v1/stores/{storeId:D}/products/{productId}", new
        {
            operation_id = "m024-edit-1",
            base_version = 1,
            payload = new { group_id = "GRP-B" }
        }, paired.Session.Token);
        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        Assert.Equal("SUCCEEDED", moved.Body.GetProperty("status").GetString());
        Assert.Equal(
            "GRP-B",
            moved.Body.GetProperty("response").GetProperty("product").GetProperty("group_id").GetString());

        var listed = await _api.Get($"/v1/stores/{storeId:D}/products", paired.Session.Token);
        var item = Assert.Single(listed.Body.GetProperty("items").EnumerateArray());
        Assert.Equal("GRP-B", item.GetProperty("group_id").GetString());

        var unknown = await _api.Patch($"/v1/stores/{storeId:D}/products/{productId}", new
        {
            operation_id = "m024-edit-2",
            base_version = 2,
            payload = new { group_id = "GRP-MISSING" }
        }, paired.Session.Token);
        Assert.Equal(HttpStatusCode.Conflict, unknown.StatusCode);
        Assert.Equal("UNKNOWN_GROUP", unknown.Body.GetProperty("status").GetString());

        var cleared = await _api.Patch($"/v1/stores/{storeId:D}/products/{productId}", new
        {
            operation_id = "m024-edit-3",
            base_version = 2,
            payload = new { group_id = (string?)null }
        }, paired.Session.Token);
        Assert.Equal(HttpStatusCode.OK, cleared.StatusCode);
        var afterClear = await _api.Get($"/v1/stores/{storeId:D}/products", paired.Session.Token);
        var clearedItem = Assert.Single(afterClear.Body.GetProperty("items").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, clearedItem.GetProperty("group_id").ValueKind);
    }
}
