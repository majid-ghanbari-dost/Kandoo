using Kandoo.Hub;
using Xunit;

namespace Kandoo.Hub.Tests;

public sealed class CustomerPhoneFormatTests
{
    [Theory]
    [InlineData("09120000101", "+989120000101")]
    [InlineData("9120000101", "+989120000101")]
    [InlineData("+989120000101", "+989120000101")]
    [InlineData("00989120000101", "+989120000101")]
    [InlineData("98 912 000 0101", "+989120000101")]
    [InlineData("0912-000-0101", "+989120000101")]
    [InlineData("۰۹۱۲۰۰۰۰۰۱۰۱", "+989120000101")]
    public void Normalize_AcceptsIranianMobileFormats(string input, string expected)
    {
        Assert.Equal(expected, CustomerPhoneFormat.Normalize(input));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("02188776655")]
    [InlineData("+982188776655")]
    [InlineData("0912000010")]
    [InlineData("091200001011")]
    [InlineData("+989120000101 ext 2")]
    [InlineData("++989120000101")]
    [InlineData("09+120000101")]
    public void Normalize_RejectsInvalidOrNonMobileNumbers(string? input)
    {
        Assert.Null(CustomerPhoneFormat.Normalize(input));
    }
}
