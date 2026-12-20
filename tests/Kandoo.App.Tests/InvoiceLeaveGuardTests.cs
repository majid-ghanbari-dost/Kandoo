using Kandoo.App.Logic;
using Xunit;

namespace Kandoo.App.Tests;

public sealed class InvoiceLeaveGuardTests
{
    [Fact]
    public void InvoiceRegistersSharedLeaveGuardAndPreservesSaveNavigation()
    {
        var page = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/CreateInvoicePage.xaml.cs"));
        Assert.Contains("KandooTopBar.SetLeaveGuard(this, ConfirmLeaveAsync)", page, StringComparison.Ordinal);
        Assert.Contains("FormDirtyState.HasChanges(_formBaseline, CaptureFormValues())", page, StringComparison.Ordinal);
        Assert.Contains("تغییرات ذخیره‌نشده دارید", page, StringComparison.Ordinal);
        Assert.Contains("خروج بدون ذخیره", page, StringComparison.Ordinal);
        Assert.Contains("ماندن", page, StringComparison.Ordinal);
        Assert.Contains("KandooTopBar.NavigateBackAsync(this)", page, StringComparison.Ordinal);
        Assert.Contains("await Navigation.PopAsync()", page, StringComparison.Ordinal);
        foreach (var field in new[] { "CustomerNameEntry.Text", "CustomerPhoneEntry.Text", "CustomerPhoneSwitch.IsToggled", "PrintCheckbox.IsChecked", "ProductTagEntry.Text", "ProductNameEntry.Text", "QuantityEntry.Text", "UnitPriceEntry.Text", "foreach (var item in _items)" })
            Assert.Contains(field, page, StringComparison.Ordinal);
    }

    [Fact]
    public void SnapshotComparisonDetectsRevertedEditsAndAddedLine()
    {
        string?[] initial = ["", "", "True", "False", "", "", ""];
        string?[] changed = ["", "", "False", "False", "", "", ""];
        string?[] added = ["", "", "True", "False", "", "", "", "synthetic-product", null, "1", "100"];
        Assert.False(FormDirtyState.HasChanges(initial, initial));
        Assert.True(FormDirtyState.HasChanges(initial, changed));
        Assert.True(FormDirtyState.HasChanges(initial, added));
        Assert.False(FormDirtyState.HasChanges(initial, ["", "", "True", "False", "", "", ""]));
    }
}
