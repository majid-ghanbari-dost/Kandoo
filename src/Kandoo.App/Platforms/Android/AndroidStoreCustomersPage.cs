using System.Collections.ObjectModel;

namespace Kandoo.App;

internal sealed class AndroidStoreCustomersPage : ContentPage
{
    // Fixed pair (ink glyphs on a honey button), identical in both themes.
    private static readonly Color InkOnHoney = StoreSidebarHelper.Ink;

    private readonly HttpClient _httpClient = new();
    private readonly HubConnectionSettings? _settings;
    private readonly ObservableCollection<CustomerRow> _rows = new();
    private readonly Entry _searchEntry;
    private readonly CollectionView _customersView;
    private readonly Label _statusLabel;
    private readonly Label _emptyLabel;
    private IReadOnlyList<CustomerRow> _allRows = Array.Empty<CustomerRow>();
    private bool _loaded;

    public AndroidStoreCustomersPage(HubConnectionSettings? settings)
    {
        _settings = HubConnectionResolver.Resolve(settings) ?? settings;
        _searchEntry = new Entry
        {
            Placeholder = "جست‌وجو: نام یا شماره",
            ClearButtonVisibility = ClearButtonVisibility.WhileEditing,
            BackgroundColor = StoreSidebarHelper.FieldBackground,
            TextColor = StoreSidebarHelper.FieldText,
            PlaceholderColor = StoreSidebarHelper.FieldPlaceholder,
            FontFamily = "Vazirmatn",
            FontSize = 16,
            MinimumHeightRequest = 48
        };
        _searchEntry.TextChanged += (_, _) => ApplySearch();
        _statusLabel = MakeLabel(string.Empty, 13, StoreSidebarHelper.MutedInk);
        _emptyLabel = MakeLabel("هنوز مشتری ثبت نشده است. با صدور فاکتور همراه شمارهٔ موبایل، مشتری به فهرست افزوده می‌شود.", 14, StoreSidebarHelper.MutedInk);
        _emptyLabel.HorizontalTextAlignment = TextAlignment.Center;
        _emptyLabel.IsVisible = false;

        var refresh = new Button
        {
            Text = "بروزرسانی",
            BackgroundColor = StoreSidebarHelper.Honey,
            TextColor = InkOnHoney,
            CornerRadius = 8,
            MinimumHeightRequest = 44,
            FontFamily = "Vazirmatn-Bold"
        };
        refresh.Clicked += async (_, _) => await LoadCustomersAsync();

        _customersView = new CollectionView
        {
            ItemsSource = _rows,
            SelectionMode = SelectionMode.None,
            ItemSizingStrategy = ItemSizingStrategy.MeasureAllItems,
            ItemsLayout = new LinearItemsLayout(ItemsLayoutOrientation.Vertical) { ItemSpacing = 10 },
            ItemTemplate = new DataTemplate(() => BuildCustomerCard()),
            VerticalOptions = LayoutOptions.FillAndExpand
        };

        var body = new Grid
        {
            Padding = new Thickness(16, 12),
            RowSpacing = 10,
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Star)
            }
        };
        body.Add(_searchEntry, 0, 0);
        body.Add(refresh, 0, 1);
        body.Add(_statusLabel, 0, 2);
        var listHost = new Grid();
        listHost.Add(_customersView);
        listHost.Add(_emptyLabel);
        body.Add(listHost, 0, 3);

        Content = AndroidStorePhoneChrome.CreatePhoneRoot(
            this, "مشتری‌ها", body, () => _settings, AndroidStoreTab.More);
        AndroidStoreOfflineBanner.Attach(this);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (!_loaded)
            await LoadCustomersAsync();
    }

    private async Task LoadCustomersAsync()
    {
        if (_settings is null)
        {
            _statusLabel.Text = "برای بارگذاری مشتری‌ها، فروشگاه را به هاب جفت کنید.";
            _emptyLabel.Text = "اتصال هاب پیکربندی نشده است.";
            _emptyLabel.IsVisible = true;
            return;
        }

        _statusLabel.Text = "در حال بارگذاری مشتری‌ها…";
        try
        {
            var result = await new HubCustomersDataSource(_httpClient, _settings).LoadDirectoryAsync();
            _allRows = result.Customers;
            _loaded = true;
            ApplySearch();
            _statusLabel.Text = result.StatusNote ?? $"{_allRows.Count} مشتری از هاب بارگذاری شد.";
        }
        catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException or System.Text.Json.JsonException or TaskCanceledException)
        {
            _allRows = Array.Empty<CustomerRow>();
            ApplySearch();
            _statusLabel.Text = $"بارگذاری مشتری‌ها ناموفق بود: {exception.Message}";
        }
    }

    private void ApplySearch()
    {
        var filtered = CustomerDirectoryFilter.Apply(_allRows, _searchEntry.Text);
        _rows.Clear();
        foreach (var row in filtered)
            _rows.Add(row);
        _emptyLabel.IsVisible = _rows.Count == 0;
        if (_allRows.Count > 0 && _rows.Count == 0)
            _emptyLabel.Text = "مشتری مطابق جست‌وجو پیدا نشد.";
        else if (_allRows.Count == 0 && _settings is not null)
            _emptyLabel.Text = "هنوز مشتری ثبت نشده است. با صدور فاکتور همراه شمارهٔ موبایل، مشتری به فهرست افزوده می‌شود.";
    }

    private static View BuildCustomerCard()
    {
        var name = MakeLabel(string.Empty, 16, StoreSidebarHelper.Ink, bold: true);
        name.SetBinding(Label.TextProperty, nameof(CustomerRow.Name));
        var phone = MakeLabel(string.Empty, 13, StoreSidebarHelper.MutedInk);
        phone.SetBinding(Label.TextProperty, nameof(CustomerRow.Phone));
        var purchases = MakeLabel(string.Empty, 13, StoreSidebarHelper.Ink);
        purchases.SetBinding(Label.TextProperty, new Binding(nameof(CustomerRow.TotalPurchasesRials), stringFormat: "جمع خرید: {0:N0} ریال"));
        var outstanding = MakeLabel(string.Empty, 13, StoreSidebarHelper.Review, bold: true);
        outstanding.SetBinding(Label.TextProperty, new Binding(nameof(CustomerRow.OutstandingRials), stringFormat: "طلب: {0:N0} ریال"));

        var details = new VerticalStackLayout { Spacing = 4, Children = { phone, purchases, outstanding } };
        var nameAndStatus = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }
        };
        nameAndStatus.Add(name, 0, 0);
        var detailButton = new Button
        {
            Text = "جزئیات",
            FontSize = 12,
            Padding = new Thickness(10, 4),
            MinimumHeightRequest = 36,
            BackgroundColor = StoreSidebarHelper.WaxSurface,
            TextColor = StoreSidebarHelper.FieldText,
            CornerRadius = 8
        };
        detailButton.Clicked += async (sender, _) =>
        {
            if ((sender as Element)?.BindingContext is CustomerRow customer)
            {
                var invoices = customer.Invoices.Count == 0
                    ? "فاکتور اخیر ثبت نشده است."
                    : string.Join("\n", customer.Invoices.Select(invoice => $"{invoice.InvoiceNumber} — {invoice.AmountDisplay}"));
                var page = Application.Current?.Windows.FirstOrDefault()?.Page;
                if (page is not null)
                    await KandooDialog.ShowAsync(page, customer.Name, $"{customer.Phone}\nجمع خرید: {customer.TotalDisplay}\nطلب: {customer.OutstandingDisplay}\n{invoices}", "بستن");
            }
        };
        nameAndStatus.Add(detailButton, 1, 0);

        var stack = new VerticalStackLayout
        {
            Spacing = 6,
            Children = { nameAndStatus, details }
        };
        var border = new Border
        {
            BackgroundColor = StoreSidebarHelper.CardSurface,
            Stroke = StoreSidebarHelper.DividerCream,
            StrokeThickness = 1,
            Padding = new Thickness(14, 12),
            Content = stack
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
