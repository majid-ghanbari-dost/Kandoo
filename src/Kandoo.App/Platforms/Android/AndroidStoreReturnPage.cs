using System.Text.Json;

namespace Kandoo.App;

internal sealed class AndroidStoreReturnPage : ContentPage
{
    private readonly HttpClient _httpClient = new();
    private readonly HubConnectionSettings? _settings;
    private readonly Entry _invoiceNumber = MakeEntry("شمارهٔ فاکتور");
    private readonly Entry _quantity = MakeEntry("تعداد برگشتی");
    private readonly Entry _reason = MakeEntry("دلیل برگشت (الزامی)");
    private readonly Picker _productPicker = new()
    {
        Title = "کالای مرتبط (اختیاری)",
        BackgroundColor = StoreSidebarHelper.FieldBackground,
        TextColor = StoreSidebarHelper.FieldText,
        FontFamily = "Vazirmatn",
        MinimumHeightRequest = 48
    };
    private readonly Picker _refundPicker = new()
    {
        Title = "روش بازپرداخت",
        Items = { "نقدی", "کارت", "کسر از طلب" },
        SelectedIndex = 0,
        BackgroundColor = StoreSidebarHelper.FieldBackground,
        TextColor = StoreSidebarHelper.FieldText,
        FontFamily = "Vazirmatn",
        MinimumHeightRequest = 48
    };
    private readonly Label _status = MakeLabel(string.Empty, StoreSidebarHelper.MutedInk);
    private readonly Label _history = MakeLabel("هنوز رویداد برگشتی ثبت نشده است.", StoreSidebarHelper.MutedInk);
    private IReadOnlyList<ProductRow> _products = Array.Empty<ProductRow>();

    public AndroidStoreReturnPage(HubConnectionSettings? settings)
    {
        _settings = HubConnectionResolver.Resolve(settings) ?? settings;
        _quantity.Keyboard = Keyboard.Numeric;
        var form = new VerticalStackLayout
        {
            Padding = new Thickness(16),
            Spacing = 10
        };
        form.Add(MakeLabel("برگشت فاکتور", StoreSidebarHelper.Ink, 22, bold: true));
        form.Add(MakeLabel("فاکتور اصلی پاک نمی‌شود؛ یک رویداد برگشت ثبت می‌شود.", StoreSidebarHelper.MutedInk));
        form.Add(MakeField("شمارهٔ فاکتور", _invoiceNumber));
        form.Add(MakeField("کالا (اختیاری)", _productPicker));
        form.Add(MakeField("تعداد برگشتی", _quantity));
        form.Add(MakeField("دلیل (الزامی)", _reason));
        form.Add(MakeField("روش بازپرداخت", _refundPicker));

        var submit = new Button
        {
            Text = "ثبت برگشت",
            BackgroundColor = StoreSidebarHelper.Review,
            TextColor = Colors.White,
            FontFamily = "Vazirmatn-Bold",
            FontSize = 16,
            CornerRadius = 8,
            MinimumHeightRequest = 48
        };
        submit.Clicked += async (_, _) => await SubmitAsync();
        form.Add(submit);
        form.Add(_status);
        form.Add(MakeLabel("رویدادهای ثبت‌شده روی این دستگاه", StoreSidebarHelper.Ink, 17, bold: true));
        form.Add(_history);

        Content = AndroidStorePhoneChrome.CreatePhoneRoot(
            this, "برگشت فاکتور", new ScrollView { Content = form }, () => _settings, AndroidStoreTab.Invoice);
        AndroidStoreOfflineBanner.Attach(this);
        RefreshLocalHistory();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_settings is null)
        {
            _status.Text = "برای ثبت برگشت، فروشگاه را به هاب جفت کنید.";
            return;
        }

        if (_products.Count == 0)
        {
            try
            {
                _products = await new HubProductDataSource(_httpClient, _settings).LoadProductsAsync(null, null, 200);
                _productPicker.Items.Clear();
                _productPicker.Items.Add("بدون کالای انبار");
                foreach (var product in _products)
                    _productPicker.Items.Add($"{product.Name} — موجودی: {product.StockDisplay}");
                _productPicker.SelectedIndex = 0;
            }
            catch (Exception exception) when (IsExpected(exception))
            {
                _status.Text = $"دریافت فهرست کالا انجام نشد؛ برگشت را بدون اتصال به موجودی ثبت کنید. {exception.Message}";
            }
        }
    }

    private async Task SubmitAsync()
    {
        var maxSold = (long?)null;
        if (!HubReturnsDataSource.TryValidateReturnForm(
                _invoiceNumber.Text,
                _quantity.Text,
                _reason.Text,
                maxSold,
                out var normalizedInvoice,
                out var quantityMillis,
                out var validationError))
        {
            _status.Text = validationError;
            return;
        }

        if (_settings is null)
        {
            _status.Text = "برای ثبت رویداد برگشت، اتصال هاب لازم است.";
            return;
        }

        var selected = _productPicker.SelectedIndex > 0 && _productPicker.SelectedIndex <= _products.Count
            ? _products[_productPicker.SelectedIndex - 1]
            : null;
        var refundMethod = _refundPicker.SelectedIndex switch
        {
            1 => ReturnRefundMethod.Card,
            2 => ReturnRefundMethod.CreditDeduction,
            _ => ReturnRefundMethod.Cash
        };

        _status.Text = "در حال ثبت رویداد برگشت…";
        try
        {
            var source = new HubReturnsDataSource(_httpClient, _settings);
            var outcome = await source.SubmitReturnAsync(new ReturnSubmissionInput(
                InvoiceNumber: normalizedInvoice,
                ReturnQuantityMillis: quantityMillis,
                Reason: _reason.Text?.Trim() ?? string.Empty,
                RefundMethod: refundMethod,
                ProductId: selected?.ProductId,
                ProductName: selected?.Name,
                CurrentProductStockMillis: selected?.StockMillis,
                ProductBaseVersion: selected?.Version));
            _status.Text = outcome.UserMessage;
            _quantity.Text = string.Empty;
            _reason.Text = string.Empty;
            RefreshLocalHistory();
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _status.Text = $"ثبت برگشت ناموفق بود: {exception.Message}";
        }
    }

    private void RefreshLocalHistory()
    {
        if (_settings is null)
            return;
        try
        {
            var events = new HubReturnsDataSource(_httpClient, _settings).ReadLocalRecords();
            _history.Text = events.Count == 0
                ? "هنوز رویداد برگشتی ثبت نشده است."
                : string.Join("\n", events.TakeLast(5).Reverse().Select(item =>
                    $"فاکتور {item.InvoiceNumber} · {item.QuantityDisplay} · {item.RefundDisplay} · {item.RecordedAtUtc.ToLocalTime():yyyy/MM/dd HH:mm}"));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _history.Text = $"خواندن دفتر رویداد برگشت ناموفق بود: {exception.Message}";
        }
    }

    private static View MakeField(string label, View field)
    {
        var stack = new VerticalStackLayout
        {
            Spacing = 4,
            Children = { MakeLabel(label, StoreSidebarHelper.MutedInk, 13), field }
        };
        var border = new Border
        {
            BackgroundColor = StoreSidebarHelper.CardSurface,
            Stroke = StoreSidebarHelper.DividerCream,
            StrokeThickness = 1,
            Padding = new Thickness(12, 8),
            Content = stack
        };
        StoreSidebarHelper.ApplyRoundedCorners(border, 8);
        return border;
    }

    private static Entry MakeEntry(string placeholder) => new()
    {
        Placeholder = placeholder,
        BackgroundColor = StoreSidebarHelper.FieldBackground,
        TextColor = StoreSidebarHelper.FieldText,
        PlaceholderColor = StoreSidebarHelper.FieldPlaceholder,
        FontFamily = "Vazirmatn",
        FontSize = 16,
        MinimumHeightRequest = 44
    };

    private static Label MakeLabel(string text, Color color, double size = 14, bool bold = false) => new()
    {
        Text = text,
        TextColor = ThemeText(color),
        FontFamily = bold ? "Vazirmatn-Bold" : "Vazirmatn",
        FontSize = size,
        LineBreakMode = LineBreakMode.WordWrap
    };

    // PO Android test 2026-12-21 (PM): labels were given the light-theme ink / muted-ink constants,
    // which are dark brown on the dark card in the dark theme. Ink and muted ink are mapped to the
    // theme-aware field text and secondary text; accent colours pass through unchanged.
    private static Color ThemeText(Color color) =>
        color == StoreSidebarHelper.Ink ? StoreSidebarHelper.FieldText
        : color == StoreSidebarHelper.MutedInk ? StoreSidebarHelper.SecondaryText
        : color == StoreSidebarHelper.Review ? StoreSidebarHelper.StatusReview
        : color;

    private static bool IsExpected(Exception exception) => exception is ArgumentException or
        FormatException or HttpRequestException or InvalidOperationException or JsonException or
        TaskCanceledException or IOException or UnauthorizedAccessException;
}
