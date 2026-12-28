namespace Kandoo.App;

/// <summary>
/// PO 2026-12-28: the invoices page offers issuing a new invoice directly.
/// </summary>
public partial class InvoicesListPage
{
    private bool _newInvoiceAdded;

    protected override void OnHandlerChanged()
    {
        base.OnHandlerChanged();
        if (_newInvoiceAdded || LoadButton.Parent is not Layout host)
        {
            return;
        }

        _newInvoiceAdded = true;
        var button = new Button
        {
            Text = "صدور فاکتور جدید",
            Style = KandooStyles.Find(this, "PrimaryButtonStyle"),
            HorizontalOptions = LayoutOptions.Start
        };
        button.Clicked += async (_, _) =>
        {
            var settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
            if (settings is null)
            {
                StatusLabel.Text = "ابتدا اتصال فروشگاه را انجام دهید.";
                return;
            }

            await Navigation.PushAsync(new CreateInvoicePage(settings));
        };
        host.Children.Insert(host.Children.IndexOf(LoadButton), button);
    }
}
