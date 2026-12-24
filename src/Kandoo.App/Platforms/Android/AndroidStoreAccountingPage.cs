namespace Kandoo.App;

internal sealed class AndroidStoreAccountingPage : ContentPage
{
    // Fixed pair (ink glyphs on a honey button/chip), identical in both themes.
    private static readonly Color InkOnHoney = StoreSidebarHelper.Ink;

    private readonly HttpClient _httpClient = new();
    private readonly HubConnectionSettings? _settings;
    private readonly Label _status = MakeLabel(string.Empty, 13, StoreSidebarHelper.MutedInk);
    private readonly VerticalStackLayout _metrics = new() { Spacing = 10 };
    private readonly CheckBox _professionalView = new() { Color = StoreSidebarHelper.Honey };
    private AccountingStatsView? _stats;
    private AccountingSummaryView? _summary;
    private AccountingPeriodKind _period = AccountingPeriodKind.Today;
    private bool _loaded;

    public AndroidStoreAccountingPage(HubConnectionSettings? settings)
    {
        _settings = HubConnectionResolver.Resolve(settings) ?? settings;
        var periodButtons = new HorizontalStackLayout { Spacing = 8 };
        AddPeriodButton(periodButtons, "امروز", AccountingPeriodKind.Today);
        AddPeriodButton(periodButtons, "این هفته", AccountingPeriodKind.Week);
        AddPeriodButton(periodButtons, "این ماه", AccountingPeriodKind.Month);

        var professionalRow = new HorizontalStackLayout
        {
            Spacing = 8,
            Children =
            {
                _professionalView,
                MakeLabel("نمای حرفه‌ای (برای حسابدار)", 14, StoreSidebarHelper.Ink)
            }
        };
        _professionalView.CheckedChanged += (_, _) => RenderMetrics();

        var refresh = new Button
        {
            Text = "بروزرسانی",
            BackgroundColor = StoreSidebarHelper.Honey,
            TextColor = InkOnHoney,
            CornerRadius = 8,
            MinimumHeightRequest = 44,
            FontFamily = "Vazirmatn-Bold"
        };
        refresh.Clicked += async (_, _) => await LoadAsync();

        var body = new VerticalStackLayout
        {
            Padding = new Thickness(16, 12),
            Spacing = 12,
            Children = { periodButtons, professionalRow, refresh, _status, _metrics }
        };
        Content = AndroidStorePhoneChrome.CreatePhoneRoot(
            this, "حسابداری", new ScrollView { Content = body }, () => _settings, AndroidStoreTab.More);
        AndroidStoreOfflineBanner.Attach(this);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (!_loaded)
            await LoadAsync();
    }

    private async Task LoadAsync()
    {
        if (_settings is null)
        {
            _status.Text = "برای بارگذاری گزارش حسابداری، فروشگاه را به کامپیوتر مرکزی وصل کنید.";
            return;
        }

        _status.Text = "در حال بارگذاری گزارش حسابداری…";
        try
        {
            var source = new HubAccountingDataSource(_httpClient, _settings);
            _stats = await source.LoadStatsAsync();
            _summary = await source.LoadSummaryAsync();
            _loaded = true;
            _status.Text = $"آخرین بروزرسانی: {_summary.GeneratedJalaliDateDisplay}";
            RenderMetrics();
        }
        catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException or System.Text.Json.JsonException or TaskCanceledException or ArgumentException)
        {
            _status.Text = $"گزارش حسابداری در دسترس نیست: {exception.Message}";
            _metrics.Children.Clear();
            _metrics.Children.Add(MakeLabel("دادهٔ حسابداری از کامپیوتر مرکزی فروشگاه دریافت نشد؛ ارقام تخمینی نمایش داده نمی‌شود.", 14, StoreSidebarHelper.Review));
        }
    }

    private void AddPeriodButton(HorizontalStackLayout host, string text, AccountingPeriodKind period)
    {
        var button = new Button
        {
            Text = text,
            BackgroundColor = period == _period ? StoreSidebarHelper.Honey : StoreSidebarHelper.WaxSurface,
            TextColor = period == _period ? InkOnHoney : StoreSidebarHelper.FieldText,
            FontFamily = period == _period ? "Vazirmatn-Bold" : "Vazirmatn",
            FontSize = 13,
            MinimumHeightRequest = 40,
            Padding = new Thickness(14, 6),
            CornerRadius = 20
        };
        button.Clicked += (_, _) =>
        {
            _period = period;
            foreach (var child in host.Children.OfType<Button>())
            {
                var isSelected = child == button;
                child.BackgroundColor = isSelected ? StoreSidebarHelper.Honey : StoreSidebarHelper.WaxSurface;
                child.TextColor = isSelected ? InkOnHoney : StoreSidebarHelper.FieldText;
                child.FontFamily = isSelected ? "Vazirmatn-Bold" : "Vazirmatn";
            }
            RenderMetrics();
        };
        host.Add(button);
    }

    private void RenderMetrics()
    {
        _metrics.Children.Clear();
        if (_stats is null || _summary is null)
            return;

        var period = _stats.ForPeriod(_period);
        _metrics.Children.Add(MetricCard("فروش", period.SalesDisplay, "جمع فاکتورهای صادرشده در این بازه"));
        _metrics.Children.Add(MetricCard("سود (خلاصهٔ فعلی)", _summary.ProfitDisplay,
            $"سود فقط برای کالاهای دارای قیمت خرید محاسبه شده؛ {_summary.ProfitExcludedItems:N0} ردیف از محاسبه خارج است."));
        _metrics.Children.Add(MetricCard("طلب از مشتری‌ها", _summary.ReceivablesDisplay,
            $"وضعیت فعلی · {_summary.ReceivableInvoiceCount:N0} فاکتور پرداخت‌نشده"));
        _metrics.Children.Add(MetricCard("ارزش موجودی انبار", _summary.StockValueDisplay,
            $"وضعیت فعلی · {_summary.UnpricedProductsCount:N0} کالا قیمت خرید ندارد."));

        var paymentMethods = new VerticalStackLayout
        {
            Spacing = 6,
            Children =
            {
                MakeLabel("فروش این بازه به تفکیک روش پرداخت", 15, StoreSidebarHelper.Ink, bold: true),
                MakeLabel($"کارت‌خوان: {period.CardReader.AmountDisplay}", 13, StoreSidebarHelper.Ink),
                MakeLabel($"کارت‌به‌کارت: {period.CardToCard.AmountDisplay}", 13, StoreSidebarHelper.Ink),
                MakeLabel($"نقدی: {period.Cash.AmountDisplay}", 13, StoreSidebarHelper.Ink),
                MakeLabel($"ثبت‌نشده: {period.Unknown.AmountDisplay}", 13, StoreSidebarHelper.MutedInk)
            }
        };
        _metrics.Children.Add(WrapCard(paymentMethods));

        if (_professionalView.IsChecked)
        {
            _metrics.Children.Add(MetricCard("میانگین مبلغ فاکتور", period.AverageInvoiceDisplay,
                $"{period.InvoiceCountDisplay} فاکتور در بازهٔ انتخابی"));
            foreach (var entry in _summary.LedgerRows.Take(8))
                _metrics.Children.Add(MetricCard(entry.Account, $"بدهکار {entry.DebitDisplay} · بستانکار {entry.CreditDisplay}", entry.SourceBadgeText));
        }
    }

    private static View MetricCard(string title, string value, string detail)
    {
        var content = new VerticalStackLayout
        {
            Spacing = 4,
            Children =
            {
                MakeLabel(title, 13, StoreSidebarHelper.MutedInk),
                MakeLabel(value, 22, StoreSidebarHelper.Ink, bold: true),
                MakeLabel(detail, 12, StoreSidebarHelper.MutedInk)
            }
        };
        return WrapCard(content);
    }

    private static View WrapCard(View content)
    {
        var border = new Border
        {
            BackgroundColor = StoreSidebarHelper.CardSurface,
            Stroke = StoreSidebarHelper.DividerCream,
            StrokeThickness = 1,
            Padding = new Thickness(14, 12),
            Content = content
        };
        StoreSidebarHelper.ApplyRoundedCorners(border, 12);
        return border;
    }

    private static Label MakeLabel(string text, double size, Color color, bool bold = false) => new()
    {
        Text = text,
        FontFamily = bold ? "Vazirmatn-Bold" : "Vazirmatn",
        FontSize = size,
        TextColor = ThemeText(color),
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
}
