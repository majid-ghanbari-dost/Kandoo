using System.Security.Cryptography;
using System.Text.Json;

using Kandoo.App.Logic;

namespace Kandoo.App;

public partial class CustomersPage : ContentPage
{
    private readonly HttpClient _httpClient = StoreSidebarHelper.CreateHubHttpClient();
    private HubConnectionSettings? _settings;
    private IReadOnlyList<CustomerRow> _allCustomers = Array.Empty<CustomerRow>();
    private CustomerRow? _selectedCustomer;
    private bool _showingSyntheticPreview;
    private string? _lastError;

    public CustomersPage(HubConnectionSettings? settings = null)
    {
        _settings = HubConnectionResolver.Resolve(settings) ?? settings;
        InitializeComponent();
        StoreSidebarHelper.AttachSidebar(
            this,
            SidebarHost,
            StoreSidebarSection.Customers,
            () => _settings);
        StoreSidebarHelper.ApplyRoundedCorners(SearchBorder, 10);
        StoreSidebarHelper.ApplyRoundedCorners(TableCard, 16);
        StoreSidebarHelper.ApplyRoundedCorners(EmptyState, 16);
        StoreSidebarHelper.ApplyRoundedCorners(DetailCard, 16);
        StoreSidebarHelper.ApplyRoundedCorners(SyntheticBanner, 10);

        SizeChanged += OnPageSizeChanged;
        StatusLabel.Text = HasValidSettings(_settings)
            ? "آماده بارگذاری مشتری‌ها."
            : "تنظیمات اتصال به هاب یافت نشد؛ ابتدا راه‌اندازی یا جفت‌سازی را انجام دهید.";
        RenderDetailCard(null);
        UpdateEmptyState(isEmpty: true, errorMessage: null);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        if (HasValidSettings(_settings) && !_showingSyntheticPreview)
        {
            await LoadFromHubAsync();
        }
    }

    private void OnPageSizeChanged(object? sender, EventArgs e)
    {
        if (Width <= 0)
            return;

        if (Width < 860)
        {
            MasterDetailGrid.ColumnDefinitions.Clear();
            MasterDetailGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            Grid.SetColumn(MasterColumn, 0);
            Grid.SetRow(MasterColumn, 0);
            Grid.SetColumn(DetailCard, 0);
            Grid.SetRow(DetailCard, 1);
        }
        else
        {
            MasterDetailGrid.ColumnDefinitions.Clear();
            MasterDetailGrid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(2, GridUnitType.Star)));
            MasterDetailGrid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(1, GridUnitType.Star)));
            Grid.SetColumn(MasterColumn, 0);
            Grid.SetRow(MasterColumn, 0);
            Grid.SetColumn(DetailCard, 1);
            Grid.SetRow(DetailCard, 0);
        }
    }

    private async void OnOpenReceivablesClicked(object? sender, EventArgs e)
    {
        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        await Navigation.PushAsync(new ReceivablesPage(_settings));
    }

    private async void OnOpenReturnsClicked(object? sender, EventArgs e)
    {
        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        await Navigation.PushAsync(new ReturnsPage(_settings));
    }

    private void OnToggleSyntheticClicked(object? sender, EventArgs e)
    {
        _showingSyntheticPreview = !_showingSyntheticPreview;
        if (_showingSyntheticPreview)
        {
            _allCustomers = HubCustomersDataSource.CreateSyntheticPreviewRows();
            SyntheticBanner.IsVisible = true;
            ToggleSyntheticButton.Text = "بستن پیش‌نمایش ساختگی";
            StatusLabel.Text = "پیش‌نمایش چیدمان با داده ساختگی (غیرواقعی).";
            RenderCustomerList();
        }
        else
        {
            _allCustomers = Array.Empty<CustomerRow>();
            SyntheticBanner.IsVisible = false;
            ToggleSyntheticButton.Text = "پیش‌نمایش ساختگی";
            StatusLabel.Text = "پیش‌نمایش ساختگی بسته شد.";
            RenderCustomerList();
        }
    }

    private void OnSearchTextChanged(object? sender, TextChangedEventArgs e) => RenderCustomerList();

    // Empty/error-state retry: the boards draw no refresh button, so reloading is offered through the state that needs it.
    private async void OnRetryLoadClicked(object? sender, EventArgs e)
    {
        _showingSyntheticPreview = false;
        SyntheticBanner.IsVisible = false;
        ToggleSyntheticButton.Text = "پیش‌نمایش ساختگی";
        await LoadFromHubAsync();
    }

    private async Task LoadFromHubAsync()
    {
        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        if (!HasValidSettings(_settings))
        {
            ToggleSyntheticButton.IsVisible = true;
            StatusLabel.Text = "تنظیمات اتصال به هاب و نشست دستگاه لازم است.";
            UpdateEmptyState(isEmpty: true, errorMessage: null);
            return;
        }

        _lastError = null;
        try
        {
            var source = new HubCustomersDataSource(_httpClient, _settings!);
            var directory = await source.LoadDirectoryAsync();
            _allCustomers = directory.Customers;
            ToggleSyntheticButton.IsVisible = directory.Origin == CustomerDataOrigin.HubEndpointUnavailable;
            StatusLabel.Text = directory.StatusNote ??
                FormattableString.Invariant($"{_allCustomers.Count} مشتری دریافت شد.");
            RenderCustomerList();
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _lastError = StorePageDiagnostics.RecordPageError(nameof(CustomersPage), exception, _settings);
            _allCustomers = Array.Empty<CustomerRow>();
            CustomerItems.Children.Clear();
            RenderDetailCard(null);
            var isOffline = exception is HttpRequestException or TaskCanceledException;
            StatusLabel.Text = isOffline
                ? HubServiceMessages.UnavailableTitle
                : "خطا در دریافت مشتری‌ها.";
            // M-025 item 4: the card shows the shared sentence only. The exception stays in
            // _lastError (behind "کپی گزارش خطا") so no English text or port number reaches the screen.
            UpdateEmptyState(isEmpty: true, errorMessage: HubServiceMessages.UnavailableTitle, isHubOffline: isOffline);
        }
    }

    private void RenderCustomerList()
    {
        var visible = CustomerDirectoryFilter.Apply(_allCustomers, SearchEntry.Text);
        CustomerItems.Children.Clear();

        if (_selectedCustomer is null || !visible.Any(c => c.CustomerId == _selectedCustomer.CustomerId))
        {
            _selectedCustomer = visible.FirstOrDefault();
        }

        foreach (var row in visible)
        {
            var isSelected = _selectedCustomer is not null && row.CustomerId == _selectedCustomer.CustomerId;
            CustomerItems.Add(BuildCustomerRowView(row, isSelected));
        }

        RenderDetailCard(_selectedCustomer);
        UpdateEmptyState(isEmpty: visible.Count == 0, errorMessage: null);
    }

    private View BuildCustomerRowView(CustomerRow row, bool isSelected)
    {
        var wrapper = new VerticalStackLayout { Spacing = 0 };
        wrapper.Add(new BoxView
        {
            HeightRequest = 1,
            Color = StoreThemeColors.CardHairline
        });

        var grid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(new GridLength(2, GridUnitType.Star)),
                new ColumnDefinition(new GridLength(130)),
                new ColumnDefinition(new GridLength(130)),
                new ColumnDefinition(new GridLength(120)),
            },
            Padding = new Thickness(16, 12),
            ColumnSpacing = 8,
            BackgroundColor = isSelected ? StoreThemeColors.WaxSurface : StoreThemeColors.Card
        };

        grid.Add(new Label
        {
            Text = row.Name,
            FontFamily = "Vazirmatn-Bold",
            FontSize = 15,
            TextColor = StoreThemeColors.PrimaryText,
            VerticalOptions = LayoutOptions.Center
        }, 0, 0);

        grid.Add(new Label
        {
            Text = row.Phone,
            FontFamily = "Vazirmatn",
            FontSize = 14,
            TextColor = StoreThemeColors.MutedDeepText,
            VerticalOptions = LayoutOptions.Center
        }, 1, 0);

        grid.Add(new Label
        {
            Text = row.TotalDisplay,
            FontFamily = "Vazirmatn-Bold",
            FontSize = 14,
            TextColor = StoreThemeColors.GreenInlineText,
            VerticalOptions = LayoutOptions.Center
        }, 2, 0);

        grid.Add(new Label
        {
            Text = row.OutstandingDisplay,
            FontFamily = row.OutstandingRials > 0 ? "Vazirmatn-Bold" : "Vazirmatn",
            FontSize = 14,
            TextColor = row.OutstandingRials > 0 ? StoreThemeColors.ReviewInlineText : StoreThemeColors.PrimaryText,
            VerticalOptions = LayoutOptions.Center
        }, 3, 0);

        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) =>
        {
            _selectedCustomer = row;
            RenderCustomerList();
        };
        grid.GestureRecognizers.Add(tap);

        wrapper.Add(grid);
        return wrapper;
    }

    private void RenderDetailCard(CustomerRow? customer)
    {
        RecentInvoicesStack.Children.Clear();
        if (customer is null)
        {
            DetailCustomerNameLabel.Text = "مشتری انتخاب نشده";
            DetailPhoneLabel.Text = "—";
            DetailTotalLabel.Text = "۰ ریال";
            DetailOutstandingLabel.Text = "۰ ریال";
            DetailOutstandingLabel.TextColor = StoreThemeColors.PrimaryText;
            RecentInvoicesStack.Add(new Label
            {
                Text = "برای مشاهدهٔ جزئیات و آخرین فاکتورها، یک مشتری را از فهرست انتخاب کنید.",
                FontFamily = "Vazirmatn",
                FontSize = 13,
                TextColor = StoreThemeColors.MutedDeepText
            });
            return;
        }

        DetailCustomerNameLabel.Text = customer.Name;
        DetailPhoneLabel.Text = customer.Phone;
        DetailTotalLabel.Text = customer.TotalDisplay;
        DetailOutstandingLabel.Text = customer.OutstandingDisplay;
        DetailOutstandingLabel.TextColor = customer.OutstandingRials > 0
            ? StoreThemeColors.ReviewInlineText
            : StoreThemeColors.PrimaryText;

        if (customer.Invoices.Count == 0)
        {
            RecentInvoicesStack.Add(new Label
            {
                Text = "فاکتور ثبت‌شده‌ای برای نمایش وجود ندارد.",
                FontFamily = "Vazirmatn",
                FontSize = 13,
                TextColor = StoreThemeColors.MutedDeepText
            });
            return;
        }

        foreach (var invoice in customer.Invoices)
        {
            var invRow = new Grid
            {
                ColumnDefinitions =
                {
                    new ColumnDefinition(GridLength.Star),
                    new ColumnDefinition(GridLength.Auto)
                },
                Padding = new Thickness(0, 6)
            };
            invRow.Add(new Label
            {
                Text = invoice.InvoiceNumber,
                FontFamily = "Vazirmatn",
                FontSize = 14,
                TextColor = StoreThemeColors.PrimaryText
            }, 0, 0);
            invRow.Add(new Label
            {
                Text = invoice.AmountDisplay,
                FontFamily = "Vazirmatn-Bold",
                FontSize = 14,
                TextColor = StoreThemeColors.PrimaryText
            }, 1, 0);
            RecentInvoicesStack.Add(invRow);
            RecentInvoicesStack.Add(new BoxView
            {
                HeightRequest = 1,
                Color = StoreThemeColors.CardHairline
            });
        }
    }

    private async void OnCopyReportClicked(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_lastError))
            return;

        try
        {
            await Clipboard.Default.SetTextAsync(_lastError);
            CopyReportButton.Text = "گزارش کپی شد";
        }
        catch (Exception)
        {
            CopyReportButton.Text = HubServiceMessages.CopyReportFailed;
        }
    }

    private void UpdateEmptyState(bool isEmpty, string? errorMessage, bool isHubOffline = false)
    {
        EmptyState.IsVisible = isEmpty;
        TableCard.IsVisible = !isEmpty;
        var hasError = !string.IsNullOrWhiteSpace(errorMessage);
        EmptyState.Stroke = hasError
            ? StoreSidebarHelper.Review
            : (KandooTheme.Current() == AppTheme.Dark
                ? Color.FromArgb("#3D3225")
                : StoreSidebarHelper.DividerCream);
        EmptyState.StrokeThickness = hasError ? 2 : 1;
        RetryLoadButton.IsVisible = hasError;
        CopyReportButton.IsVisible = hasError;
        CopyReportButton.Text = "کپی گزارش خطا";
        EmptyTitleLabel.Text = hasError
            ? (isHubOffline ? HubServiceMessages.UnavailableTitle : HubServiceMessages.UnexpectedTitle)
            : "هیچ مشتری ثبت نشده است";
        // PO defect (empty state unreadable in light theme): the title color is owned by the
        // XAML AppThemeBinding (Light=Ink / Dark=DarkText) on EmptyTitleLabel — same fix as the
        // Products empty state. An imperative assignment here kept the pre-toggle theme color
        // after a runtime Moon/Sun switch (cream on the white card, 1.18:1). The error accent
        // stays with the Review stroke plus the Review/DarkReview EmptyStateErrorLabel.
        EmptySubtitleLabel.Text = hasError
            ? (isHubOffline
                ? HubServiceMessages.UnavailableSubtitle
                : HubServiceMessages.UnexpectedSubtitle)
            : "با صدور فاکتور با شماره موبایل، مشتری به فهرست اضافه می‌شود.";
        // M-025 item 4: this label used to show exception.Message, which is where the owner read
        // "No connection could be made because the target machine actively refused it
        // (localhost:49545)". The technical text now lives only in the copied report.
        EmptyStateErrorLabel.Text = string.Empty;
        EmptyStateErrorLabel.IsVisible = false;
    }

    private static bool HasValidSettings(HubConnectionSettings? settings) =>
        settings is not null &&
        !string.IsNullOrWhiteSpace(settings.BaseUrl) &&
        settings.StoreId != Guid.Empty &&
        !string.IsNullOrWhiteSpace(settings.SessionToken);

    private static bool IsExpected(Exception exception) => exception is ArgumentException or
        FormatException or HttpRequestException or JsonException or InvalidOperationException or
        TaskCanceledException or CryptographicException;
}
