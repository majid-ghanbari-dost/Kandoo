using Kandoo.App.Logic;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// M-031 §1/§2 gates — the back control is a tab-shaped «← بازگشت» at the left of the title row,
/// navigation is parent-based (sub-page → its opener, section page → Home, never on Home), and
/// leaving a form with unsaved edits asks «تغییرات ذخیره‌نشده دارید» first. Esc / Alt+Left are the
/// keyboard equivalents. The pure dirty-state rule is tested directly; the MAUI wiring is pinned
/// against source (no UI host or installed build is claimed here).
/// PO-02/PO-03 (2026-12-11): the rail switches tabs in ONE transition (never through Home) and the
/// back control and the theme toggle sit together at the LEFT end of the dedicated top bar.
/// </summary>
public sealed class M031BackNavigationTests
{
    private static string Read(string relativePath) =>
        File.ReadAllText(Path.Combine(FindRepoRoot(), relativePath));

    [Fact]
    public void DirtyState_IsFalseForAnUntouchedForm()
    {
        string?[] baseline = { "بادکنک", "کرومی", "سبز", null };
        Assert.False(FormDirtyState.HasChanges(baseline, baseline.ToArray()));
    }

    [Fact]
    public void DirtyState_IgnoresTrailingWhitespaceTypedByAccident()
    {
        string?[] baseline = { "بادکنک", "12000" };
        string?[] current = { "بادکنک ", " 12000" };
        Assert.False(FormDirtyState.HasChanges(baseline, current));
    }

    [Fact]
    public void DirtyState_TrueForARealEdit()
    {
        string?[] baseline = { "بادکنک", "کرومی" };
        string?[] current = { "بادکنک", "کروم مات" };
        Assert.True(FormDirtyState.HasChanges(baseline, current));
    }

    [Fact]
    public void DirtyState_TrueWhenADynamicFieldRowAppears()
    {
        string?[] baseline = { "بادکنک" };
        string?[] current = { "بادکنک", "جنس" };
        Assert.True(FormDirtyState.HasChanges(baseline, current));
    }

    [Fact]
    public void BackControl_IsTabShapedWithLeftArrowAndPersianLabel()
    {
        var source = Read("src/Kandoo.App/KandooTopBar.cs");
        Assert.Contains("Text = \"← بازگشت\"", source, StringComparison.Ordinal);
        Assert.Contains("FlowDirection = FlowDirection.LeftToRight", source, StringComparison.Ordinal);
        Assert.Contains("HeightRequest = 40", source, StringComparison.Ordinal);
        Assert.Contains("CornerRadius = 10", source, StringComparison.Ordinal);
    }

    [Fact]
    public void BackControl_IsHiddenOnHomeAndShownOnlyWithAParent()
    {
        var source = Read("src/Kandoo.App/KandooTopBar.cs");
        Assert.Contains(
            "parts.BackButton.IsVisible = !parts.IsHomePage && (pushed || stackCount > 1);",
            source,
            StringComparison.Ordinal);
        Assert.Contains("if (stackCount <= 1)", source, StringComparison.Ordinal);
    }

    [Fact]
    public void BackControl_OwnsTheLeftCornerOfTheTitleRow()
    {
        var source = Read("src/Kandoo.App/KandooTopBar.cs");
        Assert.Contains("Grid.SetColumn(back, 2);", source, StringComparison.Ordinal);
        Assert.Contains("Grid.SetColumn(moon, 1);", source, StringComparison.Ordinal);
    }

    /// <summary>
    /// PO-03 (PO test 2026-12-11, screens 36/37/44): the back control and the light/dark toggle sit
    /// TOGETHER at the LEFT end of one dedicated top bar on every page — not beside the page title,
    /// not in the middle of the wizard card, not at the top right of Home.
    /// </summary>
    [Fact]
    public void TopBar_PO03_BackAndThemeToggleSitTogetherAtTheLeftEndOfTheDedicatedBar()
    {
        var source = Read("src/Kandoo.App/KandooTopBar.cs");

        // The title-row integration is switched off for every page.
        Assert.Contains("private const bool PlaceControlsInTitleRow = false;", source, StringComparison.Ordinal);
        Assert.Contains("integrated = PlaceControlsInTitleRow && TryPlaceControlsBesidePageTitle(", source, StringComparison.Ordinal);

        // The dedicated bar is left-to-right: column 0 (the left end) is the back control, the
        // theme toggle is the next column, the rest of the row is empty.
        Assert.Contains("FlowDirection = FlowDirection.LeftToRight", source, StringComparison.Ordinal);
        Assert.Contains("Grid.SetColumn(back, 0);", source, StringComparison.Ordinal);
        Assert.Contains("Grid.SetColumn(moon, 1);", source, StringComparison.Ordinal);
        Assert.Contains("Grid.SetColumn(sun, 1);", source, StringComparison.Ordinal);
        Assert.Contains("back.HorizontalOptions = LayoutOptions.Start;", source, StringComparison.Ordinal);
        Assert.Contains("moon.HorizontalOptions = LayoutOptions.Start;", source, StringComparison.Ordinal);
    }

    [Fact]
    public void ProductEditor_EscapeClosesTheGroupPopoverFirst()
    {
        var source = Read("src/Kandoo.App/ProductEditorPage.xaml.cs");
        Assert.Contains("KandooTopBar.SetEscapeInterceptor(this, CloseOpenPopoverOnEscape);", source, StringComparison.Ordinal);
        Assert.Contains("CreateGroupPopover.IsVisible = false;", source, StringComparison.Ordinal);
        Assert.Contains("EditGroupPopover.IsVisible = false;", source, StringComparison.Ordinal);
    }

    [Fact]
    public void SidebarShell_MarksHomeAsTheOnlyPageWithoutAParent()
    {
        var source = Read("src/Kandoo.App/StoreSidebarHelper.cs");
        Assert.Contains("KandooTopBar.Attach(", source, StringComparison.Ordinal);
        Assert.Contains("isSectionPage: true,", source, StringComparison.Ordinal);
        Assert.Contains("isHomePage: activeSection == StoreSidebarSection.Home", source, StringComparison.Ordinal);
    }

    /// <summary>
    /// The rail's sections are siblings, not a stack: switching tabs must leave exactly
    /// «Home → section» so back always lands on Home. PO-02 (2026-12-11): the previous mechanism
    /// (PopToRootAsync, then PushAsync on the popped page's own Navigation) left the operator on
    /// Home because a popped page's Navigation no longer reaches the NavigationPage. The new
    /// mechanism inserts the destination UNDER the current page while that page is still attached,
    /// removes the pages between, and pops the current page: one transition, never through Home.
    /// </summary>
    [Fact]
    public void SidebarTabs_DoNotBuildAStackSoBackAlwaysLandsOnHome()
    {
        var source = Read("src/Kandoo.App/StoreSidebarHelper.cs");
        Assert.Contains("stack.Count > 1 && stack.Contains(current)", source, StringComparison.Ordinal);
        Assert.Contains("navigation.RemovePage(stale);", source, StringComparison.Ordinal);
        Assert.Contains("navigation.InsertPageBefore(destination, current);", source, StringComparison.Ordinal);
        Assert.Contains("await navigation.PopAsync();", source, StringComparison.Ordinal);
        Assert.Contains("await navigation.PushAsync(destination);", source, StringComparison.Ordinal);

        // The mechanism that stranded the operator on Home must not come back.
        Assert.DoesNotContain("await navigation.PopToRootAsync(false);", source, StringComparison.Ordinal);
        Assert.DoesNotContain("await navigation!.PushAsync(destination);", source, StringComparison.Ordinal);
    }

    [Fact]
    public void BackControl_AsksTheLeaveGuardBeforePopping()
    {
        var source = Read("src/Kandoo.App/KandooTopBar.cs");
        Assert.Contains("public static void SetLeaveGuard(ContentPage page, Func<Task<bool>>? guard)", source, StringComparison.Ordinal);
        Assert.Contains("if (page.GetValue(LeaveGuardProperty) is Func<Task<bool>> guard)", source, StringComparison.Ordinal);
        Assert.Contains("back vetoed by leave guard", source, StringComparison.Ordinal);
        Assert.Contains("await page.Navigation!.PopAsync();", source, StringComparison.Ordinal);
    }

    [Fact]
    public void BackControl_HandlesEscapeAndAltLeftOnWindows()
    {
        var source = Read("src/Kandoo.App/KandooTopBar.cs");
        Assert.Contains("#if WINDOWS", source, StringComparison.Ordinal);
        Assert.Contains("Windows.System.VirtualKey.Escape", source, StringComparison.Ordinal);
        Assert.Contains("Windows.System.VirtualKey.Left", source, StringComparison.Ordinal);
        Assert.Contains("Windows.System.VirtualKey.GoBack", source, StringComparison.Ordinal);
        Assert.Contains("Windows.System.VirtualKey.Menu", source, StringComparison.Ordinal);
        Assert.Contains("Microsoft.UI.Xaml.UIElement.KeyUpEvent", source, StringComparison.Ordinal);
        Assert.Contains("handledEventsToo: true", source, StringComparison.Ordinal);
        Assert.Contains("public static void SetEscapeInterceptor(ContentPage page, Func<bool>? interceptor)", source, StringComparison.Ordinal);
    }

    [Fact]
    public void ProductEditor_AsksBeforeDroppingUnsavedEdits()
    {
        var source = Read("src/Kandoo.App/ProductEditorPage.xaml.cs");
        Assert.Contains("KandooTopBar.SetLeaveGuard(this, ConfirmLeaveAsync);", source, StringComparison.Ordinal);
        Assert.Contains("\"تغییرات ذخیره‌نشده دارید\"", source, StringComparison.Ordinal);
        Assert.Contains("\"خروج بدون ذخیره\"", source, StringComparison.Ordinal);
        Assert.Contains("\"ماندن\"", source, StringComparison.Ordinal);
        Assert.Contains("FormDirtyState.HasChanges(_formBaseline, CaptureFormValues())", source, StringComparison.Ordinal);
    }

    [Fact]
    public void ProductEditor_ReturnsToTheListAndMarksTheRowAfterASave()
    {
        var source = Read("src/Kandoo.App/ProductEditorPage.xaml.cs");
        Assert.Contains("ProductsPage.RequestHighlight(created.ProductId);", source, StringComparison.Ordinal);
        Assert.Contains("ProductsPage.RequestHighlight(_editingProduct.ProductId);", source, StringComparison.Ordinal);
        var returns = source.Split("await KandooTopBar.NavigateBackAsync(this);").Length - 1;
        Assert.True(returns >= 2, $"expected the create and edit saves to return to the parent, found {returns}.");
        // «ثبت و بعدی» must stay on the cleared form, not navigate away.
        Assert.Contains("CreateNameEntry.Focus();", source, StringComparison.Ordinal);
    }

    [Fact]
    public void ProductsList_MarksTheSavedRowOnce()
    {
        var source = Read("src/Kandoo.App/ProductsPage.xaml.cs");
        Assert.Contains("public static void RequestHighlight(string? productId)", source, StringComparison.Ordinal);
        Assert.Contains("_highlightProductId = _pendingHighlightProductId;", source, StringComparison.Ordinal);
        Assert.Contains("_pendingHighlightProductId = null;", source, StringComparison.Ordinal);
        Assert.Contains("کالای تازه ثبت یا ویرایش‌شده", source, StringComparison.Ordinal);
        Assert.Contains("BodyScroll.ScrollToAsync(highlighted, ScrollToPosition.Center, animated: false)", source, StringComparison.Ordinal);
    }

    /// <summary>
    /// Merge-seam pin: main's additive `confirmLeave:` (customer phone lane) and this lane's
    /// `SetLeaveGuard` must be the SAME seam, and the keyboard paths must honour it too — Esc,
    /// Alt+Left and the mouse back button all route through <c>NavigateBackAsync</c>.
    /// </summary>
    [Fact]
    public void ConfirmLeaveSeamIsTheSameGuardAndCoversEveryLeavePath()
    {
        var topBar = Read("src/Kandoo.App/KandooTopBar.cs");
        Assert.Contains("Func<Task<bool>>? confirmLeave = null", topBar, StringComparison.Ordinal);
        Assert.Contains("page.SetValue(LeaveGuardProperty, confirmLeave);", topBar, StringComparison.Ordinal);
        Assert.Contains("back.Clicked += async (_, _) => await NavigateBackAsync(page);", topBar, StringComparison.Ordinal);

        var otp = Read("src/Kandoo.App/CustomerOtpPage.xaml.cs");
        Assert.Contains("KandooTopBar.Attach(this, confirmLeave: ConfirmLeaveAsync);", otp, StringComparison.Ordinal);
    }

    /// <summary>
    /// The #118/`f5b972b` merge produced a file that compiled nowhere because both sides added
    /// `Logic/HubRuntime.cs` and one of them dropped the field behind a property. Keep the two in
    /// lockstep so a future merge cannot ship that hybrid again.
    /// </summary>
    [Fact]
    public void HubRuntimeNeverExposesAPropertyWithoutItsField()
    {
        var runtime = Read("src/Kandoo.App/Logic/HubRuntime.cs");
        if (runtime.Contains("LaunchPathStarted", StringComparison.Ordinal))
        {
            Assert.Contains("_started", runtime, StringComparison.Ordinal);
        }

        // main removed the flag; the file must still start the service through the supervisor
        Assert.Contains("HubSupervisor", runtime, StringComparison.Ordinal);
    }

    private static string FindRepoRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "Kandoo.sln")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("Could not locate Kandoo.sln from test base directory.");
    }
}
