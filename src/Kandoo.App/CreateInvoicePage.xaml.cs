using System.Globalization;
using System.Text.Json;

using Kandoo.App.Logic;
using Kandoo.Core;

namespace Kandoo.App;

/// <summary>
/// M-047 Task 1: the invoice page rebuilt from <c>docs/design/Invoice.dc.html</c>. The page owns no
/// technical field — the operation id is generated here and the product is chosen from the Hub
/// catalogue (tag / name / barcode) instead of a typed identifier — and every failure reaches the
/// store as a Persian sentence while the technical detail stays in «کپی گزارش خطا».
/// </summary>
public partial class CreateInvoicePage : ContentPage
{
    // The owner-session client: its handler renews a 401 once (OwnerSessionRenewalHandler), which the
    // page's previous bare client never did.
    private readonly HttpClient _httpClient = StoreSidebarHelper.CreateHubHttpClient();
    private HubConnectionSettings? _settings;
    private readonly List<InvoiceItemRow> _items = new();
    private ProductRow? _selectedProduct;
    private string? _lastError;
    private IReadOnlyList<string?> _formBaseline = Array.Empty<string?>();
    private CancellationTokenSource? _searchCancellation;

    /// <summary>Set while the page writes the picker fields itself, so a fill never re-triggers a search.</summary>
    private bool _suppressSearch;

    public CreateInvoicePage(HubConnectionSettings? settings = null)
    {
        _settings = HubConnectionResolver.Resolve(settings) ?? settings;
        InitializeComponent();

        if (DeviceInfo.Platform == DevicePlatform.Android)
        {
            // Android shows this page inside the phone chrome with the bottom tabs; the desktop rail
            // belongs to the Windows shell only (the Android files are another lane's).
            SidebarHost.IsVisible = false;
        }
        else
        {
            StoreSidebarHelper.AttachSidebar(
                this,
                SidebarHost,
                StoreSidebarSection.Invoices,
                () => _settings,
                formLayout: true);
        }

        InvoiceDateEntry.Text = JalaliDateConverter.Format(DateTimeOffset.UtcNow);
        _formBaseline = CaptureFormValues();
        KandooTopBar.SetLeaveGuard(this, ConfirmLeaveAsync);
        IssueButton.IsEnabled = HasValidSettings(_settings);
        StatusLabel.Text = HasValidSettings(_settings)
            ? "آماده صدور فاکتور."
            : "تنظیمات نشست مالک سرویس کندو یافت نشد؛ ابتدا راه‌اندازی فروشگاه را انجام دهید.";
        RenderItems();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (Application.Current is { } app)
        {
            app.RequestedThemeChanged -= OnThemeChanged;
            app.RequestedThemeChanged += OnThemeChanged;
        }

        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        if (Application.Current is { } app)
        {
            app.RequestedThemeChanged -= OnThemeChanged;
        }
    }

    /// <summary>PO-01: rows built in code keep the theme they were built with, so they are rebuilt.</summary>
    private void OnThemeChanged(object? sender, AppThemeChangedEventArgs e) =>
        Dispatcher.Dispatch(RenderItems);

    private IReadOnlyList<string?> CaptureFormValues()
    {
        var values = new List<string?>
        {
            CustomerPhoneEntry.Text, CustomerPhoneSwitch.IsToggled.ToString(),
            CustomerNameEntry.Text, PrintCheckbox.IsChecked.ToString(),
            ProductTagEntry.Text, ProductNameEntry.Text, QuantityEntry.Text, UnitPriceEntry.Text,
        };
        foreach (var item in _items)
        {
            values.Add(item.ProductName);
            values.Add(item.ProductId);
            values.Add(item.Quantity.ToString(CultureInfo.InvariantCulture));
            values.Add(item.UnitPriceRials.ToString(CultureInfo.InvariantCulture));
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
        // XAML initialises the switch before the following named elements exist.
        if (CustomerPhoneEntry is null || NoDigitalInvoiceNotice is null || DigitalInvoiceNote is null) return;
        CustomerPhoneEntry.IsEnabled = e.Value;
        if (!e.Value) CustomerPhoneEntry.Text = string.Empty;
        NoDigitalInvoiceNotice.IsVisible = !e.Value;
        DigitalInvoiceNote.IsVisible = e.Value;
    }

    // ── catalogue picker ─────────────────────────────────────────────────────────────────────

    private async void OnProductSearchTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (_suppressSearch) return;
        var query = (ProductTagEntry.Text ?? string.Empty).Trim();
        if (query.Length == 0) query = (ProductNameEntry.Text ?? string.Empty).Trim();

        _searchCancellation?.Cancel();
        _searchCancellation?.Dispose();
        _searchCancellation = new CancellationTokenSource();
        var token = _searchCancellation.Token;

        if (query.Length == 0)
        {
            ClearSearchResults();
            return;
        }

        try
        {
            // Typing must not fire a request per keystroke.
            await Task.Delay(220, token);
            await SearchProductsAsync(query, token);
        }
        catch (OperationCanceledException)
        {
            // superseded by the next keystroke
        }
    }

    private async Task SearchProductsAsync(string query, CancellationToken cancellationToken)
    {
        if (!HasValidSettings(_settings))
        {
            ProductSearchStatusLabel.IsVisible = true;
            ProductSearchStatusLabel.Text = "برای جست‌وجوی کالا، تنظیمات نشست مالک سرویس کندو لازم است.";
            return;
        }

        var normalized = HubConnectionResolver.NormalizeSearchDigits(query);
        try
        {
            var source = new HubProductDataSource(_httpClient, _settings!);
            var rows = await source.LoadProductsAsync(null, normalized, limit: 6, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            RenderSearchResults(rows);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _lastError = StorePageDiagnostics.RecordPageError(nameof(CreateInvoicePage), exception, _settings);
            CopyReportButton.IsVisible = true;
            ProductSearchStatusLabel.IsVisible = true;
            ProductSearchStatusLabel.Text = "جست‌وجوی کالا انجام نشد؛ دوباره تلاش کنید.";
        }
    }

    private void ClearSearchResults()
    {
        ProductResults.Children.Clear();
        ProductSearchStatusLabel.IsVisible = false;
    }

    private void RenderSearchResults(IReadOnlyList<ProductRow> rows)
    {
        ProductResults.Children.Clear();

        if (rows.Count == 0)
        {
            ProductSearchStatusLabel.IsVisible = true;
            ProductSearchStatusLabel.Text = "کالایی با این تگ یا نام پیدا نشد.";
            return;
        }

        ProductSearchStatusLabel.IsVisible = true;
        ProductSearchStatusLabel.Text = $"{PersianDigits.ToPersian(rows.Count.ToString(CultureInfo.InvariantCulture))} کالا پیدا شد؛ یکی را انتخاب کنید.";
        foreach (var row in rows)
        {
            var button = new Button
            {
                Text = $"{row.Name} · {row.TagDisplay} · {row.PriceDisplay}",
                FontFamily = "Vazirmatn",
                FontSize = 14,
                HorizontalOptions = LayoutOptions.Fill,
                Padding = new Thickness(12, 8),
                CornerRadius = 8,
                BackgroundColor = StoreSidebarHelper.WaxSurface,
                TextColor = StoreSidebarHelper.FieldText,
            };
            SemanticProperties.SetDescription(button, $"انتخاب کالای {row.Name}");
            button.Clicked += (_, _) => SelectProduct(row);
            ProductResults.Add(button);
        }
    }

    private void SelectProduct(ProductRow row)
    {
        _selectedProduct = row;
        _suppressSearch = true;
        ProductNameEntry.Text = row.Name;
        ProductTagEntry.Text = row.ProductTagNumber is { } tag
            ? ProductIdentityNormalizer.NormalizeDigits(tag.ToString(CultureInfo.InvariantCulture))
            : string.Empty;
        ProductTypeEntry.Text = string.IsNullOrWhiteSpace(row.Type) ? "—" : row.Type;
        ProductColorEntry.Text = string.IsNullOrWhiteSpace(row.Color) ? "—" : row.Color;
        UnitPriceEntry.Text = row.UnitPriceRials.ToString(CultureInfo.InvariantCulture);
        StockLabel.Text = $"موجودی: {HubConnectionResolver.FormatQuantityMillis(row.StockMillis)}";
        _suppressSearch = false;
        ClearSearchResults();
        UpdateLineTotal();
        StatusLabel.Text = $"کالا انتخاب شد: {row.Name}.";
    }

    private void OnQuantityChanged(object? sender, TextChangedEventArgs e) => UpdateLineTotal();

    private void UpdateLineTotal()
    {
        var quantity = ParseQuantity();
        var price = ParseUnitPrice();
        LineTotalLabel.Text = quantity > 0 && price >= 0
            ? $"جمع ردیف: {FormatRials((long)quantity * price)}"
            : "جمع ردیف: —";
    }

    private int ParseQuantity() =>
        int.TryParse(HubConnectionResolver.NormalizeSearchDigits(QuantityEntry.Text), out var quantity) &&
        quantity > 0
            ? quantity
            : 0;

    private long ParseUnitPrice() =>
        long.TryParse(HubConnectionResolver.NormalizeSearchDigits(UnitPriceEntry.Text), out var price) &&
        price >= 0
            ? price
            : -1;

    private static string FormatRials(long rials) =>
        $"{rials.ToString("N0", CultureInfo.InvariantCulture)} ریال";

    // ── invoice lines ────────────────────────────────────────────────────────────────────────

    private void OnAddRowClicked(object? sender, EventArgs e)
    {
        if (_selectedProduct is null)
        {
            StatusLabel.Text = "اول کالا را از کاتالوگ انتخاب کنید.";
            return;
        }

        var quantity = ParseQuantity();
        if (quantity == 0)
        {
            StatusLabel.Text = "تعداد باید عدد مثبت باشد.";
            return;
        }

        var price = ParseUnitPrice();
        if (price < 0)
        {
            StatusLabel.Text = "قیمت واحد معتبر نیست.";
            return;
        }

        _items.Add(new InvoiceItemRow(
            _selectedProduct.Name,
            quantity,
            price,
            (long)quantity * price,
            _selectedProduct.ProductId));
        RenderItems();
        StatusLabel.Text = $"{PersianDigits.ToPersian(_items.Count.ToString(CultureInfo.InvariantCulture))} ردیف کالا در فاکتور است.";

        _selectedProduct = null;
        ClearSearchResults();
        _suppressSearch = true;
        ProductNameEntry.Text = string.Empty;
        ProductTagEntry.Text = string.Empty;
        ProductTypeEntry.Text = string.Empty;
        ProductColorEntry.Text = string.Empty;
        UnitPriceEntry.Text = string.Empty;
        QuantityEntry.Text = "1";
        StockLabel.Text = "موجودی: —";
        LineTotalLabel.Text = "جمع ردیف: —";
        _suppressSearch = false;
        _formBaseline = CaptureFormValues();
    }

    private void OnRemoveRowClicked(object? sender, EventArgs e)
    {
        if (_items.Count == 0)
        {
            StatusLabel.Text = "ردیفی برای حذف نیست.";
            return;
        }

        _items.RemoveAt(_items.Count - 1);
        RenderItems();
        StatusLabel.Text = "ردیف آخر حذف شد.";
        _formBaseline = CaptureFormValues();
    }

    private void RemoveItem(InvoiceItemRow item)
    {
        _items.Remove(item);
        RenderItems();
        StatusLabel.Text = "ردیف حذف شد.";
        _formBaseline = CaptureFormValues();
    }

    private void RenderItems()
    {
        ItemsList.Children.Clear();
        foreach (var item in _items)
        {
            var text = new Label
            {
                Text = $"{item.ProductName} × {PersianDigits.ToPersian(item.Quantity.ToString(CultureInfo.InvariantCulture))} = {FormatRials(item.TotalRials)}",
                FontFamily = "Vazirmatn",
                FontSize = 15,
                TextColor = StoreSidebarHelper.FieldText,
                VerticalOptions = LayoutOptions.Center,
            };

            var remove = new Button
            {
                Text = "حذف",
                FontFamily = "Vazirmatn",
                FontSize = 13,
                Padding = new Thickness(10, 4),
                CornerRadius = 8,
                BackgroundColor = StoreSidebarHelper.WaxSurface,
                TextColor = StoreSidebarHelper.StatusReview,
            };
            SemanticProperties.SetDescription(remove, $"حذف ردیف {item.ProductName}");
            var captured = item;
            remove.Clicked += (_, _) => RemoveItem(captured);

            var grid = new Grid { ColumnSpacing = 8 };
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
            grid.Add(text, 0, 0);
            grid.Add(remove, 1, 0);

            var border = new Border
            {
                BackgroundColor = StoreSidebarHelper.WaxSurface,
                Padding = new Thickness(12, 8),
                StrokeThickness = 0,
                Content = grid,
            };
            StoreSidebarHelper.ApplyRoundedCorners(border, 8);
            ItemsList.Add(border);
        }
    }

    // ── issue ───────────────────────────────────────────────────────────────────────────────

    private async void OnIssueClicked(object? sender, EventArgs e)
    {
        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        if (!HasValidSettings(_settings))
        {
            StatusLabel.Text = "تنظیمات نشست مالک سرویس کندو یافت نشد؛ ابتدا راه‌اندازی فروشگاه را انجام دهید.";
            return;
        }

        var customerName = (CustomerNameEntry.Text ?? string.Empty).Trim();
        if (customerName.Length == 0)
        {
            StatusLabel.Text = "نام مشتری را وارد کنید.";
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
            StatusLabel.Text = "شماره‌ی مشتری را وارد کنید یا سوئیچ فاکتور دیجیتال را خاموش کنید.";
            return;
        }

        IssueButton.IsEnabled = false;
        _lastError = null;
        try
        {
            var dataSource = new HubInvoiceDataSource(_httpClient, _settings!);
            // The operation id is never a field: it is generated here, once per attempt.
            var operationId = $"invoice-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid():N}"[..40];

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

            // The Hub accepts an optional customer_name on issue; the settlement radios stay a
            // display-only choice because the Hub needs an integer amount per payment.
            await dataSource.IssueAsync(invoiceId, customerName);

            CopyReportButton.IsVisible = false;
            CopyStatusLabel.Text = string.Empty;
            StatusLabel.Text = PrintCheckbox.IsChecked is true
                ? "فاکتور صادر شد؛ برای مشتری چاپ می‌شود."
                : declined
                    ? "فاکتور فروش بدون شماره‌ی مشتری صادر شد؛ فاکتور دیجیتال ارسال نشد."
                    : "فاکتور صادر شد و فاکتور دیجیتال برای مشتری پیامک می‌شود.";

            LocalInvoiceHistory.MarkIssued();
            _formBaseline = CaptureFormValues();
            await Navigation.PopAsync();
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            // The store reads a sentence; the technical string goes to the report only.
            _lastError = StorePageDiagnostics.RecordPageError(nameof(CreateInvoicePage), exception, _settings);
            CopyReportButton.IsVisible = true;
            StatusLabel.Text = exception is HttpRequestException or TaskCanceledException
                ? HubServiceMessages.UnavailableTitle
                : HubServiceMessages.UnexpectedSubtitle;
        }
        finally
        {
            IssueButton.IsEnabled = true;
        }
    }

    private async void OnCopyReportClicked(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_lastError))
            return;

        try
        {
            await Clipboard.Default.SetTextAsync(_lastError);
            CopyStatusLabel.Text = HubServiceMessages.CopyReportSucceeded;
        }
        catch (Exception)
        {
            CopyStatusLabel.Text = HubServiceMessages.CopyReportFailed;
        }
    }

    private static bool HasValidSettings(HubConnectionSettings? settings) =>
        settings is not null &&
        !string.IsNullOrWhiteSpace(settings.BaseUrl) &&
        settings.StoreId != Guid.Empty &&
        !string.IsNullOrWhiteSpace(settings.SessionToken);

    private static bool IsExpected(Exception exception) => exception is ArgumentException or
        FormatException or HttpRequestException or JsonException or InvalidOperationException or
        TaskCanceledException;
}
