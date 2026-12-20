using Xunit;

namespace Kandoo.Hub.Tests;

/// <summary>
/// PM 2026-12-19: the draft endpoint used to throw ArgumentException (HTTP 500) for a customer
/// number typed as 09123456789. The accepted spellings all end in the international form.
/// </summary>
public sealed class CustomerPhoneFormatTests
{
    [Theory]
    [InlineData("09123456789", "+989123456789")]
    [InlineData("0912 345 6789", "+989123456789")]
    [InlineData("9123456789", "+989123456789")]
    [InlineData("989123456789", "+989123456789")]
    [InlineData("00989123456789", "+989123456789")]
    [InlineData("+989123456789", "+989123456789")]
    [InlineData("\u06F0\u06F9\u06F1\u06F2\u06F3\u06F4\u06F5\u06F6\u06F7\u06F8\u06F9", "+989123456789")]
    public void TypedIranianMobileBecomesInternational(string typed, string expected)
    {
        Assert.Equal(expected, CustomerPhoneFormat.Normalize(typed));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("0912")]
    [InlineData("abc")]
    [InlineData("02112345678")]
    public void NotAMobileNumberIsRejectedWithoutThrowing(string? typed)
    {
        Assert.Null(CustomerPhoneFormat.Normalize(typed));
    }
}
