using Xunit;

namespace Kandoo.App.Tests;

public sealed class M031StoreBackNavigationTests
{
    [Fact]
    public void StoreBackSurfacesShareParentPopAndDirtyFormConfirmation()
    {
        var topBar = Read("src/Kandoo.App/KandooTopBar.cs");
        var androidBack = Read("src/Kandoo.App/Platforms/Android/AndroidStoreBackNavigation.cs");
        var prompt = Read("src/Kandoo.App/StoreLeaveGuard.cs");
        var phoneChrome = Read("src/Kandoo.App/Platforms/Android/AndroidStorePhoneChrome.cs");
        var invoice = Read("src/Kandoo.App/CreateInvoicePage.xaml.cs");
        var productForm = Read("src/Kandoo.App/Platforms/Android/AndroidStoreProductCreatePage.cs");
        var returnForm = Read("src/Kandoo.App/Platforms/Android/AndroidStoreReturnPage.cs");

        Assert.Contains("Func<Task<bool>>? confirmLeave", topBar, StringComparison.Ordinal);
        // Current main stores the optional callback in the shared attached-property seam;
        // NavigateBackAsync then evaluates that guard before the parent pop.
        Assert.Contains("page.SetValue(LeaveGuardProperty, confirmLeave);", topBar, StringComparison.Ordinal);
        Assert.Contains("if (page.GetValue(LeaveGuardProperty) is Func<Task<bool>> guard)", topBar, StringComparison.Ordinal);
        Assert.Contains("bool canLeave = await guard();", topBar, StringComparison.Ordinal);
        Assert.Contains("if (!canLeave)", topBar, StringComparison.Ordinal);
        Assert.Contains("await page.Navigation.PopAsync()", androidBack, StringComparison.Ordinal);
        Assert.Contains("await page.Navigation.PopModalAsync()", androidBack, StringComparison.Ordinal);
        Assert.Contains("تغییرات ذخیره‌نشده دارید", prompt, StringComparison.Ordinal);
        Assert.Contains("ماندن", prompt, StringComparison.Ordinal);
        Assert.Contains("خروج بدون ذخیره", prompt, StringComparison.Ordinal);
        Assert.Contains("IStoreLeaveGuard leaveGuard", phoneChrome, StringComparison.Ordinal);

        foreach (var form in new[] { invoice, productForm, returnForm })
        {
            Assert.Contains("IStoreLeaveGuard", form, StringComparison.Ordinal);
            Assert.Contains("OnBackButtonPressed()", form, StringComparison.Ordinal);
            Assert.Contains("AndroidStoreBackNavigation.NavigateBackAsync(this, ConfirmLeaveAsync)", form, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ProductCreateReturnRefreshesAndRestoresCatalogSelectionAndViewport()
    {
        var products = Read("src/Kandoo.App/Platforms/Android/AndroidStoreProductsPage.cs");
        var create = Read("src/Kandoo.App/Platforms/Android/AndroidStoreProductCreatePage.cs");

        Assert.Contains("_productsView.Scrolled +=", products, StringComparison.Ordinal);
        Assert.Contains("_restoreVisibleProductId", products, StringComparison.Ordinal);
        Assert.Contains("_refreshProductsOnReturn", products, StringComparison.Ordinal);
        Assert.Contains("await RestoreProductListStateAsync()", products, StringComparison.Ordinal);
        Assert.Contains("_productsView.ScrollTo(", products, StringComparison.Ordinal);
        Assert.Contains("_highlightedProductId = created.ProductId", products, StringComparison.Ordinal);
        Assert.Contains("_onCreated?.Invoke(created)", create, StringComparison.Ordinal);
    }

    private static string Read(string path) =>
        File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(path));
}
