using Kandoo.App;
using Xunit;

namespace Kandoo.Tests;

/// <summary>
/// M-028 §3 identity normalisation — the ruled contract: trim, ي/ك → ی/ک, digits unify;
/// identity = name + type + colour + custom values only.
/// </summary>
public sealed class ProductIdentityNormalizerTests
{
    [Theory]
    [InlineData("  بادکنک  کرومی  ", "بادکنک کرومی")]
    [InlineData("كيک شکلاتي", "کیک شکلاتی")]
    [InlineData("کیک  شکلاتی", "کیک شکلاتی")]
    [InlineData("بادکنک", "بادکنک")]
    [InlineData("", "")]
    [InlineData(null, "")]
    [InlineData("   ", "")]
    public void Normalize_trims_collapses_spaces_and_maps_yeh_kaf(string? input, string expected)
    {
        Assert.Equal(expected, ProductIdentityNormalizer.Normalize(input));
    }

    [Theory]
    [InlineData("بادکنک 12", "بادکنک ۱۲")]
    [InlineData("بادکنک ۱۲", "بادکنک ۱۲")]
    [InlineData("بادکنک ١٢", "بادکنک ۱۲")]
    [InlineData("4", "۴")]
    public void Normalize_unifies_digits_to_persian(string input, string expected)
    {
        Assert.Equal(expected, ProductIdentityNormalizer.Normalize(input));
    }

    [Fact]
    public void IdentityOf_is_name_type_color_and_custom_values_only()
    {
        var identity = ProductIdentityNormalizer.IdentityOf(
            "بادکنک 12", "کرومی", "سبز", new[] { "ویژه" });

        // Same product despite price/qty/tag/barcode differences (they are not identity).
        // The type is written with Arabic yeh/kaf ("كرومي") and must normalise to "کرومی".
        var same = ProductIdentityNormalizer.IdentityOf(
            "بادکنک ۱۲", "كرومي", "سبز", new[] { "ويژه" });
        Assert.Equal(identity, same);

        // A different colour IS a different product:
        var different = ProductIdentityNormalizer.IdentityOf(
            "بادکنک ۱۲", "کرومی", "آبی", new[] { "ویژه" });
        Assert.NotEqual(identity, different);

        // A different name IS a different product:
        var differentName = ProductIdentityNormalizer.IdentityOf(
            "بادکنک ۱۳", "کرومی", "سبز", new[] { "ویژه" });
        Assert.NotEqual(identity, differentName);
    }

    [Fact]
    public void IdentityOf_separates_fields_so_boundaries_cannot_collide()
    {
        // "ab|c" style boundary: name "الف" + type "ب" must not equal name "" + type "الفب".
        var a = ProductIdentityNormalizer.IdentityOf("الف", "ب", "");
        var b = ProductIdentityNormalizer.IdentityOf("", "الف ب", "");
        Assert.NotEqual(a, b);
    }

    [Theory]
    [InlineData("1234", "۱۲۳۴")]
    [InlineData("۱۲۳۴", "۱۲۳۴")]
    [InlineData("١٢٣٤", "۱۲۳۴")]
    [InlineData("تگ ۷", "۷")]
    public void NormalizeDigits_keeps_digits_only(string input, string expected)
    {
        Assert.Equal(expected, ProductIdentityNormalizer.NormalizeDigits(input));
    }
}
