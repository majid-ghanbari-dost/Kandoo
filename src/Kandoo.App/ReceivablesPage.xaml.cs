using System.Security.Cryptography;
using System.Text.Json;

using Kandoo.App.Logic;

namespace Kandoo.App;

public sealed partial class ReceivablesPage : ContentPage
{
    private readonly HttpClient _httpClient = StoreSidebarHelper.CreateHubHttpClient();
    private HubConnectionSettings? _settings;
    private string? _lastError;

    public ReceivablesPage(HubConnectionSettings? settings = null)
    {
        _settings = HubConnectionResolver.Resolve(settings) ?? settings;
        InitializeComponent();
        StoreSidebarHelper.AttachSidebar(
            this,
            SidebarHost,
            StoreSidebarSection.Accounting,
            () => _settings);

        StoreSidebarHelper.ApplyRoundedCorners(SummaryCard, 12);
        StoreSidebarHelper.ApplyRoundedCorners(TableCard, 12);
        StoreSidebarHelper.ApplyRoundedCorners(EmptyState, 12);

        StatusLabel.Text = HasValidSettings(_settings)
            ? "آماده بارگذاری طلب از مشتری‌ها."
            : "تنظیمات اتصال به سرویس کندو یافت نشد؛ ابتدا راه‌اندازی یا جفت‌سازی را انجام دهید.";
        UpdateEmptyState(isEmpty: true, subtitle: "برای دریافت جمع طلب و بدهکاران، ارتباط با سرویس کندو لازم است.");
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        if (HasValidSettings(_settings))
        {
            await LoadFromHubAsync();
        }
    }

    private async void OnRefreshClicked(object? sender, EventArgs e) => await LoadFromHubAsync();

    private async Task LoadFromHubAsync()
    {
        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        if (!HasValidSettings(_settings))
        {
            StatusLabel.TextColor = StoreSidebarHelper.StatusReview;
            StatusLabel.Text = "نشست فعال سرویس کندو برای مشاهدهٔ طلب از مشتری‌ها لازم است.";
            UpdateEmptyState(
                isEmpty: true,
                errorMessage: "تنظیمات سرویس کندو یافت نشد.",
                isHubOffline: false);
            return;
        }

        RefreshButton.IsEnabled = false;
        _lastError = null;
        try
        {
            var accountingSource = new HubAccountingDataSource(_httpClient, _settings!);
            var summary = await accountingSource.LoadSummaryAsync();

            IReadOnlyList<CustomerRow> debtors = Array.Empty<CustomerRow>();
            try
            {
                var customerSource = new HubCustomersDataSource(_httpClient, _settings!);
                var directory = await customerSource.LoadDirectoryAsync();
                debtors = directory.Customers.Where(c => c.OutstandingRials > 0).ToArray();
            }
            catch (Exception ex) when (IsExpected(ex))
            {
                debtors = Array.Empty<CustomerRow>();
            }

            TotalReceivablesLabel.Text = summary.ReceivablesDisplay;
            ReceivablesSubNoteLabel.Text = summary.UnrecordedReceivableInvoices > 0
                ? FormattableString.Invariant($"{summary.ReceivableInvoiceCount:N0} فاکتور دارای طلب ثبت‌شده · {summary.UnrecordedReceivableInvoices:N0} فاکتور بدون ماندهٔ ثبت‌شده")
                : FormattableString.Invariant($"{summary.ReceivableInvoiceCount:N0} فاکتور دارای طلب");

            RenderDebtors(debtors, summary.ReceivableOutstandingRials);
            StatusLabel.TextColor = StoreSidebarHelper.StatusGreen;
            StatusLabel.Text = "جمع طلب و بدهکاران از رویدادهای قطعی سرویس کندو بارگذاری شد.";
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _lastError = StorePageDiagnostics.RecordPageError(nameof(ReceivablesPage), exception, _settings);
            ReceivableItems.Children.Clear();
            var isOffline = exception is HttpRequestException or TaskCanceledException;
            StatusLabel.TextColor = StoreSidebarHelper.StatusReview;
            StatusLabel.Text = isOffline ? HubServiceMessages.UnavailableTitle : "خطا در دریافت اطلاعات طلب.";
            UpdateEmptyState(
                isEmpty: true,
                errorMessage: exception.Message,
                isHubOffline: isOffline);
        }
        finally
        {
            RefreshButton.IsEnabled = true;
        }
    }

    private void RenderDebtors(IReadOnlyList<CustomerRow> debtors, long summaryOutstandingRials)
    {
        ReceivableItems.Children.Clear();
        if (debtors.Count == 0)
        {
            var note = summaryOutstandingRials > 0
                ? "جمع طلب در سرویس کندو ثبت شده است؛ فهرست تفکیکی بدهکاران در سرویس کندو هنوز فعال نیست."
                : "همهٔ فاکتورهای صادرشده تسویه شده‌اند و طلب بازی وجود ندارد.";
            UpdateEmptyState(isEmpty: true, subtitle: note);
            return;
        }

        foreach (var debtor in debtors)
        {
            ReceivableItems.Add(new BoxView { HeightRequest = 1, Color = StoreSidebarHelper.DividerCream });
            var grid = new Grid
            {
                ColumnDefinitions =
                {
                    new ColumnDefinition(new GridLength(2, GridUnitType.Star)),
                    new ColumnDefinition(new GridLength(130)),
                    new ColumnDefinition(new GridLength(140)),
                    new ColumnDefinition(new GridLength(140)),
                    new ColumnDefinition(new GridLength(120)),
                },
                Padding = new Thickness(16, 12),
                ColumnSpacing = 8
            };
            grid.Add(new Label { Text = debtor.Name, FontFamily = "Vazirmatn-Bold", FontSize = 14, TextColor = StoreSidebarHelper.FieldText, VerticalOptions = LayoutOptions.Center }, 0, 0);
            grid.Add(new Label { Text = debtor.Phone, FontFamily = "Vazirmatn", FontSize = 14, TextColor = StoreSidebarHelper.SecondaryText, VerticalOptions = LayoutOptions.Center }, 1, 0);
            grid.Add(new Label { Text = debtor.OutstandingDisplay, FontFamily = "Vazirmatn-Bold", FontSize = 14, TextColor = StoreSidebarHelper.StatusReview, VerticalOptions = LayoutOptions.Center }, 2, 0);
            grid.Add(new Label { Text = debtor.OldestUnpaidDisplay, FontFamily = "Vazirmatn", FontSize = 14, TextColor = StoreSidebarHelper.SecondaryText, VerticalOptions = LayoutOptions.Center }, 3, 0);

            var settleBtn = new Button
            {
                Text = "ثبت پرداخت",
                FontFamily = "Vazirmatn",
                FontSize = 13,
                BackgroundColor = StoreSidebarHelper.WaxSurface,
                TextColor = StoreSidebarHelper.FieldText,
                CornerRadius = 20,
                MinimumHeightRequest = 38,
                Padding = new Thickness(14, 4)
            };
            settleBtn.Clicked += async (_, _) =>
            {
                await KandooDialog.ShowAsync(
                    this,
                    "ثبت پرداخت",
                    $"ثبت رویداد تسویهٔ نسیه برای «{debtor.Name}» فعلاً پشتیبانی نمی‌شود؛ بخش بدهکاران فقط‌خواندنی است.",
                    "متوجه شدم");
            };
            grid.Add(settleBtn, 4, 0);
            ReceivableItems.Add(grid);
        }

        UpdateEmptyState(isEmpty: false);
    }

    private void UpdateEmptyState(
        bool isEmpty,
        string? subtitle = null,
        string? errorMessage = null,
        bool isHubOffline = false)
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
        RetryButton.IsVisible = hasError;
        CopyReportButton.IsVisible = hasError;
        CopyReportButton.Text = "کپی گزارش خطا";
        EmptyTitleLabel.Text = hasError
            ? (isHubOffline ? HubServiceMessages.UnavailableTitle : HubServiceMessages.UnexpectedTitle)
            : "طلب باز از مشتری‌ها وجود ندارد";
        // PO defect round (empty state unreadable in one theme): the title color is owned by
        // the XAML AppThemeBinding (Light=Ink / Dark=DarkText) on EmptyTitleLabel — same fix
        // as the Products/Customers/Devices empty states. An imperative assignment here
        // painted a fixed color that went STALE after a runtime Moon/Sun toggle (dark ink on
        // the dark card) and kept the binding from updating. The error accent stays with the
        // Review stroke plus the Review/DarkReview EmptyErrorLabel.
        EmptySubtitleLabel.Text = hasError
            ? (isHubOffline
                ? HubServiceMessages.UnavailableSubtitle
                : HubServiceMessages.UnexpectedSubtitle)
            : (subtitle ?? "همهٔ فاکتورهای صادرشده تسویه شده‌اند.");
        // M-025 item 4: no exception text (and no port number) on screen.
        EmptyErrorLabel.Text = string.Empty;
        EmptyErrorLabel.IsVisible = false;
    }

    private async void OnCopyReportClicked(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_lastError))
        {
            return;
        }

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

    private static bool HasValidSettings(HubConnectionSettings? settings) =>
        settings is not null &&
        !string.IsNullOrWhiteSpace(settings.BaseUrl) &&
        settings.StoreId != Guid.Empty &&
        !string.IsNullOrWhiteSpace(settings.SessionToken);

    private static bool IsExpected(Exception exception) => exception is ArgumentException or
        FormatException or HttpRequestException or JsonException or InvalidOperationException or
        TaskCanceledException or CryptographicException;
}
