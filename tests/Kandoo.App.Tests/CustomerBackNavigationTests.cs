using Kandoo.App;
using Xunit;

namespace Kandoo.Tests;

/// <summary>
/// M-031 §2 phone half — the ruled parent-based back rules and the unsaved-changes prompt
/// gate for the customer phone screens.
/// </summary>
public sealed class CustomerBackNavigationTests
{
    [Fact]
    public void Back_on_home_root_leaves_the_app()
    {
        Assert.Equal(CustomerBackNavigation.HomeBackAction.LeaveApp, CustomerBackNavigation.BackOnHome(homeIsModal: false));
    }

    [Fact]
    public void Back_on_home_over_a_modal_closes_to_its_parent_instead()
    {
        Assert.Equal(CustomerBackNavigation.HomeBackAction.CloseToParent, CustomerBackNavigation.BackOnHome(homeIsModal: true));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Unsaved_prompt_only_when_the_form_has_edits(bool hasEdits, bool expected)
    {
        Assert.Equal(expected, CustomerBackNavigation.ShouldPromptUnsaved(hasEdits));
    }

    [Fact]
    public void Unsaved_prompt_copy_is_the_ruled_wording()
    {
        Assert.Equal("تغییرات ذخیره‌نشده دارید", CustomerBackNavigation.UnsavedQuestion);
        Assert.Equal("ماندن", CustomerBackNavigation.UnsavedStayChoice);
        Assert.Equal("خروج بدون ذخیره", CustomerBackNavigation.UnsavedLeaveChoice);
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(1, false)]
    public void Back_target_is_the_parent_page_below_the_sub_page(int stackCount, bool expectsParent)
    {
        Assert.Equal(expectsParent, CustomerBackNavigation.BackGoesToParent(stackCount));
    }
}
