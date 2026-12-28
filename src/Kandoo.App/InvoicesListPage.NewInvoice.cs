namespace Kandoo.App;

/// <summary>
/// PO 2026-12-28: the invoices page offers issuing a new invoice directly, through the same
/// page the home screen uses.
/// </summary>
public partial class InvoicesListPage
{
    private async void OnNewInvoiceClicked(object? sender, EventArgs e)
    {
        var settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        if (settings is null)
        {
            StatusLabel.Text = "ابتدا اتصال فروشگاه را انجام دهید.";
            return;
        }

        await Navigation.PushAsync(new CreateInvoicePage(settings));
    }
}
