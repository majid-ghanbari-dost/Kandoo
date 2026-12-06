using Xunit;

namespace Kandoo.App.Tests;

public sealed class M021CustomerNumberSwitchTests
{
    [Fact]
    public void M021_InvoiceScreenRequiresPhoneByDefaultAndAllowsExplicitPerSaleDecline()
    {
        var xaml = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/CreateInvoicePage.xaml"));
        var code = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/CreateInvoicePage.xaml.cs"));
        var source = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/Logic/HubInvoiceDataSource.cs"));

        Assert.Contains("Placeholder=\"شماره موبایل مشتری (الزامی)\"", xaml, StringComparison.Ordinal);
        Assert.Contains("IsEnabled=\"True\"", xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"CustomerNoNumberSwitch\"", xaml, StringComparison.Ordinal);
        Assert.Contains("IsToggled=\"False\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Text=\"مشتری شماره نمی‌دهد\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Text=\"فاکتور دیجیتال ارسال نمی‌شود\"", xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"PrintCheckbox\"", xaml, StringComparison.Ordinal);

        Assert.Contains("CustomerPhoneEntry.IsEnabled = !e.Value", code, StringComparison.Ordinal);
        Assert.Contains("CustomerPhoneEntry.Text = string.Empty", code, StringComparison.Ordinal);
        Assert.Contains("NoDigitalInvoiceNotice.IsVisible = e.Value", code, StringComparison.Ordinal);
        Assert.Contains("if (!customerPhoneDeclined && string.IsNullOrWhiteSpace(CustomerPhoneEntry.Text))", code, StringComparison.Ordinal);
        Assert.Contains("customerPhoneDeclined ? null : CustomerPhoneEntry.Text", code, StringComparison.Ordinal);
        Assert.Contains("customerPhoneDeclined);", code, StringComparison.Ordinal);
        Assert.Contains("[\"customer_phone_declined\"] = customerPhoneDeclined", source, StringComparison.Ordinal);
        Assert.Contains("if (!customerPhoneDeclined)", source, StringComparison.Ordinal);
    }
}
