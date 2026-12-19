namespace Kandoo.App;

/// <summary>
/// PO 2026-12-18: the Invoices tab was an empty page with only a load button and no way to
/// make an invoice (the Home quick action was the only entry). The list now loads when the page
/// appears (also when the person comes back from making an invoice) and the header carries
/// the «ساخت فاکتور» button.
/// </summary>
public partial class InvoicesListPage
{
    private bool _appearLoading;

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_appearLoading)
        {
            return;
        }

        _appearLoading = true;
        try
        {
            await LoadAsync(false);
        }
        finally
        {
            _appearLoading = false;
        }
    }

    private async void OnCreateInvoiceClicked(object? sender, EventArgs e)
    {
        var settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        await Navigation.PushAsync(new CreateInvoicePage(settings));
    }
}
