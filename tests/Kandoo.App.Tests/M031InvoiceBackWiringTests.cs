using System.Text;
using Xunit;

namespace Kandoo.App.Tests;

public sealed class M031InvoiceBackWiringTests
{
    [Fact]
    public void InvoiceBackActionsConsultUnsavedConfirmation()
    {
        var page = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/CreateInvoicePage.xaml.cs"), Encoding.UTF8);
        var topBar = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/KandooTopBar.cs"), Encoding.UTF8);
        Assert.Contains("تغییرات ذخیره‌نشده دارید", page, StringComparison.Ordinal);
        Assert.Contains("خروج بدون ذخیره", page, StringComparison.Ordinal);
        Assert.Contains("ماندن", page, StringComparison.Ordinal);
        Assert.Contains("KandooTopBar.NavigateBackAsync(this)", page, StringComparison.Ordinal);
        Assert.Contains("back.Clicked += async (_, _) => await NavigateBackAsync(page)", topBar, StringComparison.Ordinal);
        Assert.Contains("confirmation.ConfirmNavigationAwayAsync()", topBar, StringComparison.Ordinal);
    }
}
