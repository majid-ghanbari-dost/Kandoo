using Kandoo.App.Logic;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// PO-10 functional tests of the type-ahead rule of the group and subgroup dropdowns: the operator
/// types a few letters and the list narrows to the matching choices (the PO's example: typing
/// «تش» suggests the group «تشریفات»).
/// </summary>
public sealed class DropdownFilterTests
{
    private static DropdownItem Item(string text) => new(Guid.NewGuid().ToString("N"), text);

    private static readonly DropdownItem Ceremonies = Item("تشریفات");
    private static readonly DropdownItem Stationery = Item("لوازم تحریر");
    private static readonly DropdownItem PartyGoods = Item("ملزومات تشریفاتی");
    private static readonly DropdownItem Toys = Item("اسباب‌بازی");

    [Fact]
    public void TwoLettersNarrowTheListToTheMatchingGroup()
    {
        var items = new[] { Stationery, Ceremonies, Toys };

        var result = DropdownFilter.Filter(items, "تش");

        Assert.Equal(new[] { Ceremonies }, result);
    }

    [Fact]
    public void ChoicesThatStartWithTheTextComeBeforeChoicesThatOnlyContainIt()
    {
        var items = new[] { PartyGoods, Stationery, Ceremonies };

        var result = DropdownFilter.Filter(items, "تش");

        Assert.Equal(new[] { Ceremonies, PartyGoods }, result);
    }

    [Fact]
    public void AnEmptyOrBlankQueryShowsEveryChoiceInItsOriginalOrder()
    {
        var items = new[] { Toys, Ceremonies, Stationery };

        Assert.Equal(items, DropdownFilter.Filter(items, null));
        Assert.Equal(items, DropdownFilter.Filter(items, ""));
        Assert.Equal(items, DropdownFilter.Filter(items, "   "));
    }

    [Fact]
    public void NothingMatchesGivesAnEmptyList()
    {
        var items = new[] { Toys, Ceremonies };

        Assert.Empty(DropdownFilter.Filter(items, "ززز"));
    }

    [Fact]
    public void ArabicLetterVariantsMatchThePersianLetters()
    {
        var books = Item("کتاب و نشریه");
        var names = Item("علی");

        Assert.Equal(new[] { books }, DropdownFilter.Filter(new[] { books, names }, "كتاب"));
        Assert.Equal(new[] { names }, DropdownFilter.Filter(new[] { books, names }, "علي"));
    }

    [Fact]
    public void PersianAndArabicDigitsMatchAsciiDigits()
    {
        var year = Item("گروه ۱۲");

        Assert.Equal(new[] { year }, DropdownFilter.Filter(new[] { year, Toys }, "12"));
        Assert.Equal(new[] { year }, DropdownFilter.Filter(new[] { year, Toys }, "١٢"));
    }

    [Fact]
    public void AHalfSpaceInTheChoiceDoesNotStopTheMatch()
    {
        // «اسباب‌بازی» is written with a zero-width non-joiner; the operator types it without.
        Assert.Equal(new[] { Toys }, DropdownFilter.Filter(new[] { Toys, Ceremonies }, "اسباببازی"));
        Assert.Equal(new[] { Toys }, DropdownFilter.Filter(new[] { Toys, Ceremonies }, "اسباب\u200cبازی"));
    }

    [Fact]
    public void LatinLettersIgnoreCase()
    {
        var gift = Item("Gift");

        Assert.Equal(new[] { gift }, DropdownFilter.Filter(new[] { gift, Toys }, "gi"));
    }

    [Fact]
    public void TheDisplayedTextIsNeverChangedByNormalisation()
    {
        var result = DropdownFilter.Filter(new[] { Toys }, "اسباب");

        Assert.Equal("اسباب\u200cبازی", result.Single().Text);
    }

    [Fact]
    public void MoreThanOneHundredChoicesAreAllReturnedByTheFilterSoTheControlCanScrollThem()
    {
        var many = Enumerable.Range(1, 250).Select(i => Item("group " + i)).ToList();

        Assert.Equal(250, DropdownFilter.Filter(many, null).Count);
        Assert.Equal(1, DropdownFilter.Filter(many, "group 250").Count);
    }
}
