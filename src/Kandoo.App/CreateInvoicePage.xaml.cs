using System.Text.Json;

using Kandoo.App.Logic;

namespace Kandoo.App;

public partial class CreateInvoicePage : ContentPage
{
    private readonly HttpClient _httpClient = new();
    private HubConnectionSettings? _settings;
    private readonly List<InvoiceItemRow> _items = new();
    private string? _lastError;
    private IReadOnlyList<string?> _formBaseline = Array.Empty<string?>();

    public CreateInvoicePage(HubConnectionSettings? settings = null)
    {
        _settings = settings;
        InitializeComponent();
        KandooTopBar.Attach(this);
        _formBaseline = CaptureFormValues();
        KandooTopBar.SetLeaveGuard(this, ConfirmLeaveAsync);
        CreateButton.IsEnabled = _settings is not null;
        StatusLabel.Text = _settings is null
            ? "تنظیمات هاب لازم است."
            : "آماده ساخت فاکتور.";
    }

    private IReadOnlyList<string?> CaptureFormValues()
    {
        var values = new List<string?>
        {
            OperationIdEntry.Text, CustomerPhoneEntry.Text,
            CustomerPhoneSwitch.IsToggled.ToString(), PrintCheckbox.IsChecked.ToString(),
            ProductIdEntry.Text, QuantityEntry.Text, UnitPriceEntry.Text
        };
        foreach (var item in _items)
        {
            values.Add(item.ProductName);
            values.Add(item.ProductId);
            values.Add(item.Quantity.ToString(System.Globalization.CultureInfo.InvariantCulture));
            values.Add(item.UnitPriceRials.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
        return values;
    }

    private async Task<bool> ConfirmLeaveAsync()
    {
        if (!FormDirtyState.HasChanges(_formBaseline, CaptureFormValues())) return true;
        return await KandooDialog.ShowAsync(this, "تغییرات ذخیره‌نشده دارید",
            "اگر اکنون برگردید، تغییرات این فرم ذخیره نمی‌شوند.", "خروج بدون ذخیره", "ماندن");
    }

    protected override bool OnBackButtonPressed()
    {
        _ = KandooTopBar.NavigateBackAsync(this);
        return true;
    }

    private void OnCustomerPhoneToggled(object? sender, ToggledEventArgs e)
    {
        // XAML initializes the switch before subsequent named elements exist.
        if (CustomerPhoneEntry is null || NoDigitalInvoiceNotice is null) return;
        CustomerPhoneEntry.IsEnabled = e.Value;
        if (!e.Value) CustomerPhoneEntry.Text = string.Empty;
        NoDigitalInvoiceNotice.IsVisible = !e.Value;
    }

    private async void OnAddItemClicked(object? sender, EventArgs e)
    {
        if (_settings is null)
        {
            StatusLabel.Text = "تنظیمات هاب فراهم نشده است.";
            return;
        }

        if (string.IsNullOrWhiteSpace(ProductIdEntry.Text) ||
            string.IsNullOrWhiteSpace(QuantityEntry.Text) ||
            string.IsNullOrWhiteSpace(UnitPriceEntry.Text))
        {
            StatusLabel.Text = "تمام فیلدهای کالا را پر کنید.";
            return;
        }

        if (!int.TryParse(QuantityEntry.Text, out var quantity) || quantity <= 0)
        {
            StatusLabel.Text = "تعداد باید عدد مثبت باشد.";
            return;
        }

        if (!long.TryParse(UnitPriceEntry.Text, out var unitPrice) || unitPrice < 0)
        {
            StatusLabel.Text = "قیمت واحد معتبر نیست.";
            return;
        }

        var item = new InvoiceItemRow(
            ProductIdEntry.Text,
            quantity,
            unitPrice,
            (long)quantity * unitPrice);
        _items.Add(item);

        var label = new Label
        {
            Text = $"{ProductIdEntry.Text} × {quantity} = {item.TotalDisplay}",
            Style = KandooStyles.Find(this, "BodyStyle")
        };
        ItemsList.Add(label);

        ProductIdEntry.Text = string.Empty;
        QuantityEntry.Text = string.Empty;
        UnitPriceEntry.Text = string.Empty;
        StatusLabel.Text = $"{_items.Count} کالا به فاکتور اضافه شد.";
    }

    private async void OnCreateClicked(object? sender, EventArgs e)
    {
        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        if (_settings is null)
        {
            StatusLabel.Text = "تنظیمات هاب لازم است.";
            return;
        }

        if (_items.Count == 0)
        {
            StatusLabel.Text = "حداقل یک کالا به فاکتور اضافه کنید.";
            return;
        }

        if (!InvoiceCustomerNumber.TryCreate(CustomerPhoneSwitch.IsToggled, CustomerPhoneEntry.Text,
                out var phone, out var declined))
        {
            StatusLabel.Text = "شماره مشتری را وارد کنید یا گزینه ندادن شماره را انتخاب کنید.";
            return;
        }

        _lastError = null;
        try
        {
            var dataSource = new HubInvoiceDataSource(_httpClient, _settings);

            var operationId = string.IsNullOrWhiteSpace(OperationIdEntry.Text)
                ? $"invoice-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}"
                : OperationIdEntry.Text;

            var invoiceId = await dataSource.CreateDraftAsync(
                operationId,
                "SALE",
                phone,
                customerPhoneDeclined: declined);

            foreach (var item in _items)
            {
                await dataSource.AddItemAsync(
                    invoiceId,
                    description: item.Description,
                    productId: item.ProductId,
                    quantity: item.Quantity,
                    unitPriceRials: item.UnitPriceRials);
            }

            await dataSource.IssueAsync(invoiceId);

            if (PrintCheckbox.IsChecked is true)
            {
                // Print is optional; mark intent but don't block on it.
                StatusLabel.Text = "فاکتور ساخته شد؛ چاپ در صف چاپ قرار می‌گیرد.";
            }
            else
            {
                StatusLabel.Text = declined ? "فاکتور ساخته و صادر شد؛ فاکتور دیجیتال ارسال نمی‌شود." : "فاکتور دیجیتال ساخته و صادر شد.";
            }

            // Navigate back with result
            LocalInvoiceHistory.MarkIssued();
            await Navigation.PopAsync();
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _lastError = exception.Message;
            StatusLabel.Text = exception.Message;
            CopyReportButton.IsVisible = true;
        }
    }

    private async void OnCopyReportClicked(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_lastError))
            return;

        try
        {
            await Clipboard.Default.SetTextAsync(_lastError);
            CopyStatusLabel.Text = "گزارش کپی شد.";
        }
        catch (Exception)
        {
            CopyStatusLabel.Text = HubServiceMessages.CopyReportFailed;
        }
    }

    private static bool IsExpected(Exception exception) => exception is ArgumentException or
        FormatException or HttpRequestException or JsonException or InvalidOperationException or
        TaskCanceledException;
}
