using Xunit;

namespace Kandoo.App.Tests;

public sealed class M025AndroidStoreConnectionTests
{
    [Fact]
    public void StoreConnectionCopyIsPersianAndHasAnActionableRetry()
    {
        var messages = Read("src/Kandoo.App/Logic/HubServiceMessages.cs");
        var banner = Read("src/Kandoo.App/Platforms/Android/AndroidStoreOfflineBanner.cs");

        Assert.Contains("سرویس کندو در دسترس نیست", messages, StringComparison.Ordinal);
        Assert.Contains("ارتباط با سرویس کندو برقرار نشد", messages, StringComparison.Ordinal);
        Assert.Contains("تلاش دوباره", messages, StringComparison.Ordinal);
        Assert.Contains("public static bool IsUnavailable(Exception exception)", messages, StringComparison.Ordinal);
        Assert.Contains("public static void Attach(ContentPage page, Func<Task>? retry = null)", banner, StringComparison.Ordinal);
        Assert.Contains("Text = HubServiceMessages.RetryLabel", banner, StringComparison.Ordinal);
        Assert.Contains("await retryAction()", banner, StringComparison.Ordinal);
    }

    [Fact]
    public void AndroidStoreHubFailuresNeverRenderExceptionTextDirectly()
    {
        var invoice = Read("src/Kandoo.App/CreateInvoicePage.xaml.cs");
        var devices = Read("src/Kandoo.App/DevicesPage.xaml.cs");
        var settings = Read("src/Kandoo.App/SettingsPage.xaml.cs");
        var products = Read("src/Kandoo.App/Platforms/Android/AndroidStoreProductsPage.cs");
        var create = Read("src/Kandoo.App/Platforms/Android/AndroidStoreProductCreatePage.cs");
        var customers = Read("src/Kandoo.App/Platforms/Android/AndroidStoreCustomersPage.cs");
        var accounting = Read("src/Kandoo.App/Platforms/Android/AndroidStoreAccountingPage.cs");
        var returns = Read("src/Kandoo.App/Platforms/Android/AndroidStoreReturnPage.cs");

        Assert.Contains("StatusLabel.Text = HubServiceMessages.ForFailure", invoice, StringComparison.Ordinal);
        Assert.Contains("StatusLabel.Text = HubServiceMessages.ForFailure", devices, StringComparison.Ordinal);
        Assert.Contains("ErrorDetailLabel.Text = isOffline", settings, StringComparison.Ordinal);
        Assert.Contains("StorePageDiagnostics.RecordPageError(nameof(AndroidStoreProductsPage)", products, StringComparison.Ordinal);
        Assert.Contains("سرویس کندو در دسترس نیست؛ نسخهٔ ذخیره‌شدهٔ فهرست نمایش داده می‌شود.", products, StringComparison.Ordinal);
        Assert.Contains("_statusLabel.Text = HubServiceMessages.ForFailure", create, StringComparison.Ordinal);
        Assert.Contains("_statusLabel.Text = HubServiceMessages.ForFailure", customers, StringComparison.Ordinal);
        Assert.Contains("_status.Text = HubServiceMessages.ForFailure", accounting, StringComparison.Ordinal);
        Assert.Contains("_status.Text = HubServiceMessages.ForFailure", returns, StringComparison.Ordinal);
    }

    private static string Read(string path) =>
        File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(path));
}
