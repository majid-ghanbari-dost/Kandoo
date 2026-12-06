using Kandoo.Hub;
using Xunit;

namespace Kandoo.Hub.Tests;

public sealed class HubLevelPolicyTests
{
    // Synthetic device IDs; policy tests do not exercise HTTP authorization or persistence.
    [Theory]
    [InlineData("SELLER", true, false, false)]
    [InlineData("OPERATOR", true, true, false)]
    [InlineData("MANAGER", true, true, true)]
    [InlineData("UNKNOWN", false, false, false)]
    public void CompanionLevelMatrix(string level, bool sell, bool edit, bool manage)
    {
        var device = Device(level);
        Assert.Equal(sell, HubLevelPolicy.CanSell(device));
        Assert.Equal(edit, HubLevelPolicy.IsOperatorOrManager(device));
        Assert.Equal(manage, HubLevelPolicy.IsManager(device));
    }

    [Theory]
    [InlineData("SELLER", true, 100L, 100L, 0L, true)]
    [InlineData("SELLER", true, 100L, 99L, 0L, false)]
    [InlineData("SELLER", false, null, 100L, 0L, false)]
    [InlineData("SELLER", true, 100L, 100L, 1L, false)]
    [InlineData("SELLER", true, null, 100L, 0L, false)]
    [InlineData("OPERATOR", false, null, 100L, 1L, true)]
    [InlineData("MANAGER", true, 100L, 99L, 1L, true)]
    [InlineData("UNKNOWN", true, 100L, 100L, 0L, false)]
    public void LinePolicyRequiresCatalogPriceAndNoDiscountForSeller(string level,
        bool hasProduct, long? catalogPrice, long price, long discount, bool expected)
    {
        Assert.Equal(expected, HubLevelPolicy.CanAddLine(Device(level), hasProduct, catalogPrice, price, discount));
    }

    [Fact]
    public void HubOwnerIsManagerButRevokedOrMissingDevicesAreDenied()
    {
        var owner = Device(null) with { DeviceRole = HubDeviceRole.Hub };
        Assert.True(HubLevelPolicy.IsManager(owner));
        Assert.False(HubLevelPolicy.CanSell(owner with { PairingStatus = HubPairingStatus.Revoked }));
        Assert.False(HubLevelPolicy.CanSell(null));
    }

    private static HubDevice Device(string? level) => new(Guid.NewGuid(), Guid.NewGuid(),
        HubDeviceRole.Companion, HubPairingStatus.Active, null, "Synthetic", "test", null, level);
}
