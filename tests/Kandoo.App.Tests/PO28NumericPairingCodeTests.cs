using Xunit;

namespace Kandoo.App.Tests;

public sealed class PO28NumericPairingCodeTests
{
    [Fact]
    public void The_Windows_Page_Shows_Eight_Digits_Matching_The_Hub_Vector()
    {
        var grant = new IssuedPairingGrant(
            "pair-1", "kandoo-vector-nonce-0001", Guid.NewGuid(), Guid.NewGuid(), DeviceLevels.Seller,
            "https://192.168.1.20:8443", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(5), "{}");

        Assert.Equal("78609083", grant.DisplayCode);
    }
}
