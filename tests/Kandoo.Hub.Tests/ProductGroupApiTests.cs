using System.Net;
using System.Text.Json;
using Xunit;

namespace Kandoo.Hub.Tests;

/// <summary>
/// M-026 §1: "Hub test for create group, create subgroup, duplicate rejection."
/// </summary>
/// <remarks>
/// Driven through the real HTTP surface (status code + error code), not only the service, because the
/// store app decides what to show from the response: 200 CREATED for the auto-selection, and
/// 409 DUPLICATE_GROUP_NAME for the inline "this name already exists" message.
/// </remarks>
public sealed class ProductGroupApiTests : IDisposable
{
    private readonly HubApiFactory _factory = new();
    private readonly HubApiClient _api;
    private readonly Guid _storeId = Guid.NewGuid();
    private readonly Guid _hubDeviceId = Guid.NewGuid();
    private readonly Guid _ownerUserId = Guid.NewGuid();
    private TestSession? _owner;

    public ProductGroupApiTests()
    {
        _api = new HubApiClient(_factory);
    }

    private async Task<TestSession> OwnerAsync() => _owner ??= await _api.Owner(_storeId, _hubDeviceId, _ownerUserId);

    private async Task<ApiResponse> CreateAsync(string groupId, string? parentGroupId, string name, string? operationId = null)
    {
        var owner = await OwnerAsync();
        return await _api.Post($"/v1/stores/{_storeId}/product-groups", new
        {
            operation_id = operationId ?? Guid.NewGuid().ToString("D"),
            group_id = groupId,
            parent_group_id = parentGroupId,
            name
        }, owner.Token);
    }

    private async Task<string[]> ListNamesAsync()
    {
        var owner = await OwnerAsync();
        var response = await _api.Get($"/v1/stores/{_storeId}/product-groups", owner.Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return response.Body.GetProperty("groups").EnumerateArray()
            .Select(item => item.GetProperty("name").GetString()!)
            .ToArray();
    }

    [Fact]
    public async Task CreateGroup_ReturnsCreatedAndAppearsAtTopLevel()
    {
        var response = await CreateAsync("g-drinks", null, "نوشیدنی");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("CREATED", response.Body.GetProperty("status").GetString());
        Assert.Equal("g-drinks", response.Body.GetProperty("group_id").GetString());
        // A top-level group has no parent, which is what makes "+ گروه" ignore the selection.
        Assert.Equal(JsonValueKind.Null, response.Body.GetProperty("parent_group_id").ValueKind);

        var names = await ListNamesAsync();
        Assert.Contains("نوشیدنی", names);
    }

    [Fact]
    public async Task CreateSubgroup_UnderAnExistingGroup_IsCreatedAndKeepsItsParent()
    {
        Assert.Equal("CREATED", (await CreateAsync("g-drinks", null, "نوشیدنی")).Body.GetProperty("status").GetString());

        var child = await CreateAsync("g-drinks-hot", "g-drinks", "گرم");

        Assert.Equal(HttpStatusCode.OK, child.StatusCode);
        Assert.Equal("CREATED", child.Body.GetProperty("status").GetString());
        Assert.Equal("g-drinks", child.Body.GetProperty("parent_group_id").GetString());
    }

    [Fact]
    public async Task CreateSubgroup_WithoutAnExistingParent_IsRejected()
    {
        // "+ زیرگروه" is disabled until a group is selected; if a client bypasses the UI, the Hub
        // must still refuse rather than create an orphan.
        var response = await CreateAsync("g-orphan", "g-missing", "بیریشه");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("UNKNOWN_PARENT_GROUP", response.Body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task DuplicateName_AtTheSameLevel_IsRejectedWith409()
    {
        Assert.Equal("CREATED", (await CreateAsync("g-drinks", null, "نوشیدنی")).Body.GetProperty("status").GetString());

        var duplicate = await CreateAsync("g-drinks-2", null, "نوشیدنی");

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("DUPLICATE_GROUP_NAME", duplicate.Body.GetProperty("code").GetString());
    }

    [Theory]
    // Trimming.
    [InlineData("نوشیدنی", "  نوشیدنی  ")]
    // Arabic yeh (U+064A) folded to Persian ی (U+06CC).
    [InlineData("نوشیدنی", "نوشيدني")]
    // Arabic kaf (U+0643) folded to Persian ک (U+06A9).
    [InlineData("کیک", "كيك")]
    public async Task DuplicateName_IsComparedAfterTrimAndNormalisation(string existing, string candidate)
    {
        Assert.Equal("CREATED", (await CreateAsync("g-base", null, existing)).Body.GetProperty("status").GetString());

        var duplicate = await CreateAsync("g-variant", null, candidate);

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("DUPLICATE_GROUP_NAME", duplicate.Body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task DuplicateName_WithPersianVersusLatinDigits_IsRejected()
    {
        // M-026 §1: Persian/Latin digits are normalised, so "کالای ۲" and "کالای 2" are one name.
        Assert.Equal("CREATED", (await CreateAsync("g-1", null, "کالای ۲")).Body.GetProperty("status").GetString());

        var duplicate = await CreateAsync("g-2", null, "کالای 2");

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("DUPLICATE_GROUP_NAME", duplicate.Body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task SameName_AtADifferentLevel_IsAllowed()
    {
        // Two levels only: a category may share its word with one of its subcategories.
        Assert.Equal("CREATED", (await CreateAsync("g-drinks", null, "نوشیدنی")).Body.GetProperty("status").GetString());

        var child = await CreateAsync("g-drinks-child", "g-drinks", "نوشیدنی");

        Assert.Equal(HttpStatusCode.OK, child.StatusCode);
        Assert.Equal("CREATED", child.Body.GetProperty("status").GetString());
    }

    [Fact]
    public async Task DuplicateSubgroupName_UnderTheSameParent_IsRejected()
    {
        Assert.Equal("CREATED", (await CreateAsync("g-drinks", null, "نوشیدنی")).Body.GetProperty("status").GetString());
        Assert.Equal("CREATED", (await CreateAsync("g-hot", "g-drinks", "گرم")).Body.GetProperty("status").GetString());

        var duplicate = await CreateAsync("g-hot-2", "g-drinks", " گرم ");

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("DUPLICATE_GROUP_NAME", duplicate.Body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task SameSubgroupName_UnderADifferentParent_IsAllowed()
    {
        Assert.Equal("CREATED", (await CreateAsync("g-drinks", null, "نوشیدنی")).Body.GetProperty("status").GetString());
        Assert.Equal("CREATED", (await CreateAsync("g-food", null, "غذا")).Body.GetProperty("status").GetString());

        var other = await CreateAsync("g-food-hot", "g-food", "گرم");

        Assert.Equal(HttpStatusCode.OK, other.StatusCode);
        Assert.Equal("CREATED", other.Body.GetProperty("status").GetString());
    }

    [Fact]
    public async Task EmptyName_IsRejected()
    {
        var response = await CreateAsync("g-blank", null, "   ");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("VALIDATION_ERROR", response.Body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task ReplayingTheSameCreateOperation_IsNotADuplicate()
    {
        // The app's 401 retry (DEF-10) re-sends the SAME operation after a successful create. That must
        // be a replay, never a "this name already exists" for the group it just made.
        var operationId = Guid.NewGuid().ToString("D");

        Assert.Equal("CREATED", (await CreateAsync("g-drinks", null, "نوشیدنی", operationId)).Body.GetProperty("status").GetString());

        var replay = await CreateAsync("g-drinks", null, "نوشیدنی", operationId);

        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal("CREATED", replay.Body.GetProperty("status").GetString());
        Assert.Single(await ListNamesAsync());
    }

    [Fact]
    public async Task ReCreatingTheSameGroup_OverHttp_IsStillCreated()
    {
        // The demo seeder and the app's retry both re-send a group that already exists at that id.
        Assert.Equal("CREATED", (await CreateAsync("g-dairy", null, "لبنیات")).Body.GetProperty("status").GetString());
        Assert.Equal("CREATED", (await CreateAsync("g-dairy", null, "لبنیات")).Body.GetProperty("status").GetString());

        Assert.Single(await ListNamesAsync());
    }

    [Fact]
    public async Task DuplicateGroupId_IsStillRejected()
    {
        // The M-026 name rule must not replace the pre-existing id rule.
        Assert.Equal("CREATED", (await CreateAsync("g-drinks", null, "نوشیدنی")).Body.GetProperty("status").GetString());

        var duplicate = await CreateAsync("g-drinks", null, "چیز دیگر");

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("DUPLICATE_GROUP_ID", duplicate.Body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task SameLevelDuplicate_IsRejectedForAnOperatorSessionToo()
    {
        // The rule lives in the Hub, so it holds for every client (phone included), not just the
        // owner session that the Windows form happens to use.
        var owner = await OwnerAsync();
        var paired = await _api.Pair(owner, _storeId, Guid.NewGuid(), "Counter");

        Assert.Equal("CREATED", (await CreateAsync("g-drinks", null, "نوشیدنی")).Body.GetProperty("status").GetString());

        var duplicate = await _api.Post($"/v1/stores/{_storeId}/product-groups", new
        {
            operation_id = Guid.NewGuid().ToString("D"),
            group_id = "g-drinks-phone",
            parent_group_id = (string?)null,
            name = "نوشيدني"
        }, paired.Session.Token);

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("DUPLICATE_GROUP_NAME", duplicate.Body.GetProperty("code").GetString());
    }

    public void Dispose() => _factory.Dispose();
}
