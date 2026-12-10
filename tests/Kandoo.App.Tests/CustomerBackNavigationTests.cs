using Kandoo.App;
using Kandoo.App.Tests;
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

    /// <summary>
    /// M-031 §2 wiring pins: the ruled behaviors must stay wired on the customer phone
    /// screens — the system back overrides, the parent-based detail back, the unsaved
    /// guard seam on the login form, and the parent-state restore on the invoices home.
    /// A refactor that silently drops any of these fails here.
    /// </summary>
    [Fact]
    public void Customer_Phone_Screens_Wire_The_Ruled_Behaviors()
    {
        string Source(string file) => File.ReadAllText(
            P31VectorReplayTests.FindRepositoryFile($"src/Kandoo.App/{file}"));

        var detail = Source("CustomerInvoiceDetailPage.xaml.cs");
        Assert.Contains("OnBackButtonPressed", detail);           // system back = same rule
        Assert.Contains("GoBackToParentAsync", detail);           // one parent-based path

        var home = Source("CustomerInvoicesPage.xaml.cs");
        Assert.Contains("OnBackButtonPressed", home);             // back on Home: leave/close
        Assert.Contains("RestoreListStateAsync", home);           // parent state restored
        Assert.Contains("_selectedInvoiceId", home);              // selected row restored
        Assert.Contains("_pendingScrollY", home);                 // scroll position restored

        var otp = Source("CustomerOtpPage.xaml.cs");
        Assert.Contains("confirmLeave: ConfirmLeaveAsync", otp);  // guard on every in-page path
        Assert.Contains("OnBackButtonPressed", otp);              // system back runs the guard
        Assert.Contains("CustomerBackNavigation.UnsavedQuestion", otp); // the ruled copy, not a local string

        var rules = Source("Logic/CustomerBackNavigation.cs");
        Assert.Contains(CustomerBackNavigation.UnsavedQuestion, rules); // copy pinned in one place
    }
}
