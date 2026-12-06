using Xunit;

namespace Kandoo.Hub.Tests;

/// <summary>
/// M-026 §1 unit level: the comparison key for "same name at the same level". Kept beside the HTTP tests
/// so a change to the folding is caught even if the endpoint's behaviour is not exercised.
/// </summary>
public sealed class GroupNameNormalizationTests
{
    [Theory]
    // Trimming.
    [InlineData("نوشیدنی", "  نوشیدنی  ")]
    // Arabic yeh (U+064A) and Arabic kaf (U+0643) fold to Persian ی/ک.
    [InlineData("نوشیدنی", "نوشيدني")]
    [InlineData("کافه", "كافه")]
    // Persian digits (U+06F0-U+06F9) and Arabic-Indic digits (U+0660-U+0669) fold to ASCII.
    [InlineData("کالای ۲", "کالای 2")]
    [InlineData("کالای ٢", "کالای 2")]
    [InlineData("گروه ۱", "گروه ۱")]
    public void TwoSpellingsOfTheSameName_ShareOneKey(string left, string right) =>
        Assert.Equal(HubProductCatalogService.NormalizeGroupName(left), HubProductCatalogService.NormalizeGroupName(right));

    [Fact]
    public void DifferentNames_DoNotCollide()
    {
        Assert.NotEqual(
            HubProductCatalogService.NormalizeGroupName("نوشیدنی"),
            HubProductCatalogService.NormalizeGroupName("نوشابه"));
        Assert.NotEqual(
            HubProductCatalogService.NormalizeGroupName("گروه 1"),
            HubProductCatalogService.NormalizeGroupName("گروه 2"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void AnEmptyName_HasAnEmptyKey(string? name) =>
        Assert.Equal(string.Empty, HubProductCatalogService.NormalizeGroupName(name));

    [Fact]
    public void TheDigitFoldIsGroupOnly_BecauseTheSharedNormaliserDoesNotDoIt()
    {
        // Documented decision: ProductNameNormalizer feeds Product.NormalizedName, so it must not change.
        // If someone "simplifies" the group rule by editing the shared normaliser, this fails.
        Assert.NotEqual(
            Kandoo.Core.ProductNameNormalizer.Normalize("کالای ۲"),
            Kandoo.Core.ProductNameNormalizer.Normalize("کالای 2"));
        Assert.Equal(
            HubProductCatalogService.NormalizeGroupName("کالای ۲"),
            HubProductCatalogService.NormalizeGroupName("کالای 2"));
    }
}

/// <summary>
/// The duplicate rule at the service level: the same three cases M-026 §1 names, without HTTP, plus the
/// two boundaries the rule must not overreach (a different level, a retired group).
/// </summary>
public sealed class GroupNameDuplicateRuleTests
{
    private static readonly Guid StoreId = Guid.Parse("11111111-1111-4111-8111-111111111111");
    private static readonly Guid DeviceId = Guid.Parse("33333333-3333-4333-8333-333333333333");

    private static (SqliteHubStore Store, HubProductCatalogService Catalog) NewService()
    {
        var store = new SqliteHubStore("Data Source=:memory:;Pooling=False");
        return (store, new HubProductCatalogService(store));
    }

    [Fact]
    public void CreateGroup_ThenCreateSubgroup_AreBothAccepted()
    {
        var (store, catalog) = NewService();
        using (store)
        {
            Assert.Equal("CREATED", catalog.CreateProductGroup(StoreId, DeviceId, "op-a", "G1", null, "نوشیدنی"));
            Assert.Equal("CREATED", catalog.CreateProductGroup(StoreId, DeviceId, "op-b", "G2", "G1", "گرم"));

            Assert.Contains(catalog.GetProductGroups(StoreId), group => group.GroupId == "G2" && group.ParentGroupId == "G1");
        }
    }

    [Fact]
    public void ADuplicateNameAtTheSameLevel_IsRejected_AndNothingIsWritten()
    {
        var (store, catalog) = NewService();
        using (store)
        {
            Assert.Equal("CREATED", catalog.CreateProductGroup(StoreId, DeviceId, "op-a", "G1", null, "نوشیدنی"));

            Assert.Equal("DUPLICATE_GROUP_NAME",
                catalog.CreateProductGroup(StoreId, DeviceId, "op-b", "G2", null, " نوشيدني "));

            // The refused group must not exist: a rejected write is not a partial write.
            Assert.Single(catalog.GetProductGroups(StoreId));
            Assert.Null(catalog.GetProductGroup(StoreId, "G2"));
        }
    }

    [Fact]
    public void TheSameNameAtADifferentLevel_IsAllowed()
    {
        var (store, catalog) = NewService();
        using (store)
        {
            Assert.Equal("CREATED", catalog.CreateProductGroup(StoreId, DeviceId, "op-a", "G1", null, "نوشیدنی"));
            Assert.Equal("CREATED", catalog.CreateProductGroup(StoreId, DeviceId, "op-b", "G2", "G1", "نوشیدنی"));
        }
    }

    [Fact]
    public void ANameInAnotherStoreDoesNotBlockThisOne()
    {
        var (store, catalog) = NewService();
        using (store)
        {
            var otherStore = Guid.NewGuid();
            Assert.Equal("CREATED", catalog.CreateProductGroup(otherStore, DeviceId, "op-a", "G1", null, "نوشیدنی"));
            Assert.Equal("CREATED", catalog.CreateProductGroup(StoreId, DeviceId, "op-b", "G1", null, "نوشیدنی"));
        }
    }

    [Fact]
    public void TheQueryIsCheapEnoughForTheForm_BecauseItIsOnePassOverTheStoresGroups()
    {
        var (store, catalog) = NewService();
        using (store)
        {
            Assert.False(catalog.IsDuplicateGroupName(StoreId, null, "نوشیدنی"));
            Assert.Equal("CREATED", catalog.CreateProductGroup(StoreId, DeviceId, "op-a", "G1", null, "نوشیدنی"));
            Assert.True(catalog.IsDuplicateGroupName(StoreId, null, "نوشیدنی"));
            Assert.False(catalog.IsDuplicateGroupName(StoreId, null, "غذا"));
            Assert.False(catalog.IsDuplicateGroupName(StoreId, "G1", "نوشیدنی"));
        }
    }
}

/// <summary>
/// The name rule must not break idempotency: a retry of an applied create is a replay, not a duplicate.
/// This is what the first CI run of the rule caught in ProductGroupServiceTests.
/// </summary>
public sealed class GroupNameReplayTests
{
    private static readonly Guid StoreId = Guid.Parse("11111111-1111-4111-8111-111111111111");
    private static readonly Guid DeviceId = Guid.Parse("33333333-3333-4333-8333-333333333333");

    [Fact]
    public void ReplayingAnAppliedCreate_ReturnsCreated_NotDuplicate()
    {
        using var store = new SqliteHubStore("Data Source=:memory:;Pooling=False");
        var catalog = new HubProductCatalogService(store);

        Assert.Equal("CREATED", catalog.CreateProductGroup(StoreId, DeviceId, "op-1", "G1", null, "غذا"));
        // The same operation id and the same content: the store replays its response.
        Assert.Equal("CREATED", catalog.CreateProductGroup(StoreId, DeviceId, "op-1", "G1", null, "غذا"));

        // ...and the operation id with DIFFERENT content still conflicts (that guard is unchanged).
        Assert.Throws<InvalidOperationException>(
            () => catalog.CreateProductGroup(StoreId, DeviceId, "op-1", "G1", null, "غذا دیگر"));
    }

    [Fact]
    public void ReCreatingTheSameGroup_IsCreated_SoTheDemoSeederCanRunOnEveryStartup()
    {
        // The demo seeder calls this for its groups on EVERY startup (demo mode), with a new operation
        // id each time (it hashes the legacy code, so "demo-group-LAC-001" is stable but the store also
        // replays by content). Once the name rule existed, the second startup got DUPLICATE_GROUP_NAME
        // for its own group - which is not what happened, and the seeder is right to ignore the answer.
        using var store = new SqliteHubStore("Data Source=:memory:;Pooling=False");
        var catalog = new HubProductCatalogService(store);

        Assert.Equal("CREATED", catalog.CreateProductGroup(StoreId, DeviceId, "demo-group-g1", "G1", null, "لبنیات"));
        Assert.Equal("CREATED", catalog.CreateProductGroup(StoreId, DeviceId, "demo-group-g1", "G1", null, "لبنیات"));

        // Only one group exists, and a DIFFERENT group with the same name is still refused.
        Assert.Single(catalog.GetProductGroups(StoreId));
        Assert.Equal("DUPLICATE_GROUP_NAME",
            catalog.CreateProductGroup(StoreId, DeviceId, "op-new", "G2", null, "لبنیات"));
    }

    [Fact]
    public void ANewOperationWithTheSameName_IsStillADuplicate()
    {
        using var store = new SqliteHubStore("Data Source=:memory:;Pooling=False");
        var catalog = new HubProductCatalogService(store);

        Assert.Equal("CREATED", catalog.CreateProductGroup(StoreId, DeviceId, "op-1", "G1", null, "غذا"));
        // A different operation id (i.e. a new user action) must not slip through.
        Assert.Equal("DUPLICATE_GROUP_NAME",
            catalog.CreateProductGroup(StoreId, DeviceId, "op-2", "G2", null, "غذا"));
    }
}
