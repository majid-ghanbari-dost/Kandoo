using System.Security.Cryptography;
using System.Text.Json;

using Kandoo.App.Logic;

namespace Kandoo.App;

public sealed partial class AccountingPage : ContentPage
{
    private enum AccountingTab
    {
        Overview,
        SalesReport,
        Receivables,
        InventoryValue
    }

    // PO-01: dark-theme twins of the light chip colours, so a chip takes BOTH its fill and its
    // label from one light/dark pair and the pair follows a runtime theme switch.
    private static readonly Color ChipLightFill = Color.FromArgb("#F5E9C8");
    private static readonly Color ChipDarkFill = Color.FromArgb("#3D3225");
    private static readonly Color ChipLightText = Color.FromArgb("#2B1D0E");
    private static readonly Color ChipDarkText = Color.FromArgb("#F4EBDD");

    private readonly HttpClient _httpClient = StoreSidebarHelper.CreateHubHttpClient();
    private HubConnectionSettings? _settings;
    private AccountingTab _activeTab = AccountingTab.Overview;
    private AccountingPeriodKind _activePeriod = AccountingPeriodKind.Today;
    private AccountingSummaryView? _summary;
    private AccountingStatsView? _stats;
    private IReadOnlyList<ProductRow> _products = Array.Empty<ProductRow>();
    private IReadOnlyDictionary<string, string> _groupNamesById = new Dictionary<string, string>(StringComparer.Ordinal);
    private IReadOnlyList<CustomerRow> _customers = Array.Empty<CustomerRow>();
    private IReadOnlyList<TopSellingProductRow> _topProducts = Array.Empty<TopSellingProductRow>();
    private string? _lastError;

    public AccountingPage(HubConnectionSettings? settings = null)
    {
        _settings = HubConnectionResolver.Resolve(settings) ?? settings;
        InitializeComponent();
        StoreSidebarHelper.AttachSidebar(
            this,
            SidebarHost,
            StoreSidebarSection.Accounting,
            () => _settings);

        ApplyRoundedChrome();
        SetProView(false);
        UpdateTabVisibility();
        UpdatePeriodChips();
        StatusLabel.Text = HasValidSettings(_settings)
            ? "آماده بارگذاری حسابداری مدیریتی از سرویس کندو."
            : "تنظیمات اتصال به سرویس کندو یافت نشد؛ ابتدا راه‌اندازی یا جفت‌سازی را انجام دهید.";
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (Application.Current is { } app)
        {
            app.RequestedThemeChanged -= OnThemeChanged;
            app.RequestedThemeChanged += OnThemeChanged;
        }

        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        if (HasValidSettings(_settings))
        {
            await LoadFromHubAsync();
        }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        if (Application.Current is { } app)
        {
            app.RequestedThemeChanged -= OnThemeChanged;
        }
    }

    /// <summary>
    /// PO-01: the table rows are built in code with the colours of the theme active when they were
    /// built; after a Moon/Sun switch they kept the old theme's text colour on the new surface.
    /// They are rebuilt on every theme change.
    /// </summary>
    private void OnThemeChanged(object? sender, AppThemeChangedEventArgs e) =>
        Dispatcher.Dispatch(RenderData);

    private void ApplyRoundedChrome()
    {
        Border[] cards =
        {
            ErrorStateCard,
            SalesKpiCard, ProfitKpiCard, ReceivablesKpiCard, StockValueKpiCard,
            PaymentBreakdownCard, UnpricedProfitBanner, ProViewBadgeBorder, ProLedgerTableCard,
            SrTotalSalesCard, SrInvoiceCountCard, SrAverageInvoiceCard, SrMethodsTableCard, SrTopProductsTableCard,
            RecTotalCard, RecTableCard, InvTotalValueCard, InvUnpricedCountCard, InvGroupTableCard
        };
        foreach (var border in cards)
        {
            StoreSidebarHelper.ApplyRoundedCorners(border, 12);
        }
    }

    private async void OnRefreshClicked(object? sender, EventArgs e) => await LoadFromHubAsync();

    private bool _isProView;

    private void OnProViewToggleClicked(object? sender, EventArgs e)
    {
        SetProView(!_isProView);
        UpdateTabVisibility();
    }

    private void SetProView(bool enabled)
    {
        _isProView = enabled;
        // PO-01: fill and label come from ONE light/dark pair that follows the theme; the honey
        // (on) state always carries dark ink.
        StyleToggle(ProViewToggleButton, enabled);
        ProViewToggleButton.Text = enabled ? "نمای حرفه‌ای روشن است" : "نمای حرفه‌ای (برای حسابدار)";
        SemanticProperties.SetDescription(
            ProViewToggleButton,
            enabled ? "نمای حرفه‌ای روشن است؛ برای خاموش‌کردن بزنید" : "نمای حرفه‌ای خاموش است؛ برای روشن‌کردن بزنید");
    }

    private void OnTabOverviewClicked(object? sender, EventArgs e) => SelectTab(AccountingTab.Overview);

    private void OnTabSalesReportClicked(object? sender, EventArgs e) => SelectTab(AccountingTab.SalesReport);

    private void OnTabReceivablesClicked(object? sender, EventArgs e) => SelectTab(AccountingTab.Receivables);

    private void OnTabInventoryValueClicked(object? sender, EventArgs e) => SelectTab(AccountingTab.InventoryValue);

    private void OnPeriodTodayClicked(object? sender, EventArgs e) => SelectPeriod(AccountingPeriodKind.Today);

    private void OnPeriodWeekClicked(object? sender, EventArgs e) => SelectPeriod(AccountingPeriodKind.Week);

    private void OnPeriodMonthClicked(object? sender, EventArgs e) => SelectPeriod(AccountingPeriodKind.Month);

    private void OnPeriodCustomClicked(object? sender, EventArgs e) => SelectPeriod(AccountingPeriodKind.Custom);

    private async void OnOpenProductsClicked(object? sender, EventArgs e)
    {
        await Navigation.PushAsync(new ProductsPage(_settings));
    }

    private async void OnOpenInvoicesClicked(object? sender, EventArgs e)
    {
        await Navigation.PushAsync(new InvoicesListPage(_settings));
    }

    private async void OnNewManualEntryClicked(object? sender, EventArgs e)
    {
        await KandooDialog.ShowAsync(
            this,
            "سند دستی",
            "ثبت سند دستی در سرویس کندو هنوز پشتیبانی نمی‌شود؛ دفتر روزنامه فعلاً فقط‌خواندنی است و از فاکتورهای صادرشده ساخته می‌شود.",
            "متوجه شدم");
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

    private void SelectTab(AccountingTab tab)
    {
        _activeTab = tab;
        if (_isProView)
        {
            SetProView(false);
        }

        UpdateTabVisibility();
    }

    private void SelectPeriod(AccountingPeriodKind period)
    {
        _activePeriod = period;
        UpdatePeriodChips();
        RenderData();
    }

    private void UpdateTabVisibility()
    {
        var isPro = _isProView;
        SubViewChipsRow.IsVisible = !isPro;

        if (isPro)
        {
            PageTitleLabel.Text = "دفتر روزنامه (نمای حرفه‌ای)";
            // The harness (and screen readers) confirm the pro view via this marker.
            SemanticProperties.SetDescription(PageTitleLabel, "دفتر روزنامه نمای حرفه‌ای");
            PeriodChipsRow.IsVisible = false;
            OverviewSection.IsVisible = false;
            SalesReportSection.IsVisible = false;
            ReceivablesSection.IsVisible = false;
            InventoryValueSection.IsVisible = false;
            ProViewSection.IsVisible = true;
            return;
        }

        ProViewSection.IsVisible = false;
        OverviewSection.IsVisible = _activeTab == AccountingTab.Overview;
        SalesReportSection.IsVisible = _activeTab == AccountingTab.SalesReport;
        ReceivablesSection.IsVisible = _activeTab == AccountingTab.Receivables;
        InventoryValueSection.IsVisible = _activeTab == AccountingTab.InventoryValue;
        PeriodChipsRow.IsVisible = _activeTab is AccountingTab.Overview or AccountingTab.SalesReport;

        PageTitleLabel.Text = _activeTab switch
        {
            AccountingTab.SalesReport => "گزارش فروش",
            AccountingTab.Receivables => "طلب از مشتری‌ها",
            AccountingTab.InventoryValue => "ارزش موجودی انبار",
            _ => "حسابداری"
        };
        SemanticProperties.SetDescription(PageTitleLabel, "صفحه حسابداری");

        StyleChip(TabOverviewChip, _activeTab == AccountingTab.Overview);
        StyleChip(TabSalesReportChip, _activeTab == AccountingTab.SalesReport);
        StyleChip(TabReceivablesChip, _activeTab == AccountingTab.Receivables);
        StyleChip(TabInventoryValueChip, _activeTab == AccountingTab.InventoryValue);
    }

    private void UpdatePeriodChips()
    {
        StyleChip(PeriodTodayChip, _activePeriod == AccountingPeriodKind.Today);
        StyleChip(PeriodWeekChip, _activePeriod == AccountingPeriodKind.Week);
        StyleChip(PeriodMonthChip, _activePeriod == AccountingPeriodKind.Month);
        StyleChip(PeriodCustomChip, _activePeriod == AccountingPeriodKind.Custom);
    }

    /// <summary>
    /// PO-01 root cause (screen 39): the chip fill was set in code to the fixed light Wax while the
    /// label (XAML) followed the theme, so in the dark theme every inactive tab was cream text on a
    /// cream fill. Fill and label now come from ONE light/dark pair that follows the theme, and the
    /// active honey chip always carries dark ink (honey is the same in both themes).
    /// </summary>
    private static void StyleChip(Button chip, bool active)
    {
        StyleToggle(chip, active);
        chip.FontFamily = active ? "Vazirmatn-Bold" : "Vazirmatn";
    }

    private static void StyleToggle(Button button, bool active)
    {
        if (active)
        {
            button.SetAppThemeColor(Button.BackgroundColorProperty, StoreSidebarHelper.Honey, StoreSidebarHelper.Honey);
            button.SetAppThemeColor(Button.TextColorProperty, ChipLightText, ChipLightText);
        }
        else
        {
            button.SetAppThemeColor(Button.BackgroundColorProperty, ChipLightFill, ChipDarkFill);
            button.SetAppThemeColor(Button.TextColorProperty, ChipLightText, ChipDarkText);
        }
    }

    private async Task LoadFromHubAsync()
    {
        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        if (!HasValidSettings(_settings))
        {
            StatusLabel.Text = "تنظیمات اتصال به سرویس کندو و توکن نشست لازم است.";
            StatusLabel.TextColor = StoreSidebarHelper.StatusReview;
            return;
        }

        RefreshButton.IsEnabled = false;
        _lastError = null;
        ErrorStateCard.IsVisible = false;
        try
        {
            var accountingSource = new HubAccountingDataSource(_httpClient, _settings!);
            _summary = await accountingSource.LoadSummaryAsync();
            _stats = await accountingSource.LoadStatsAsync();

            try
            {
                var productSource = new HubProductDataSource(_httpClient, _settings!);
                _products = await productSource.LoadAllProductsAsync();
            }
            catch (Exception ex) when (IsExpected(ex))
            {
                _products = Array.Empty<ProductRow>();
            }

            try
            {
                var editorSource = new HubProductEditorDataSource(_httpClient, _settings!);
                var groups = await editorSource.LoadGroupOptionsAsync();
                var map = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var group in groups)
                {
                    if (!string.IsNullOrWhiteSpace(group.GroupId) && !string.IsNullOrWhiteSpace(group.Name))
                    {
                        map[group.GroupId] = group.Name;
                    }
                }

                _groupNamesById = map;
            }
            catch (Exception ex) when (IsExpected(ex))
            {
                _groupNamesById = new Dictionary<string, string>(StringComparer.Ordinal);
            }

            try
            {
                var customerSource = new HubCustomersDataSource(_httpClient, _settings!);
                var directory = await customerSource.LoadDirectoryAsync();
                _customers = directory.Customers.Where(c => c.OutstandingRials > 0).ToArray();
            }
            catch (Exception ex) when (IsExpected(ex))
            {
                _customers = Array.Empty<CustomerRow>();
            }

            try
            {
                _topProducts = await accountingSource.TryLoadTopSellingProductsAsync();
            }
            catch (Exception ex) when (IsExpected(ex))
            {
                _topProducts = Array.Empty<TopSellingProductRow>();
            }

            StatusLabel.TextColor = StoreSidebarHelper.StatusGreen;
            StatusLabel.Text = "گزارش حسابداری مدیریتی از رویدادهای قطعی سرویس کندو بارگذاری شد.";
            RenderData();
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _lastError = StorePageDiagnostics.RecordPageError(nameof(AccountingPage), exception, _settings);
            var isOffline = exception is HttpRequestException or TaskCanceledException;
            StatusLabel.TextColor = StoreSidebarHelper.StatusReview;
            // M-025 item 4: shared sentence only; no "سرویس کندو", no exception text, no port number.
            // The detail stays in _lastError, behind "کپی گزارش خطا".
            StatusLabel.Text = isOffline
                ? HubServiceMessages.UnavailableTitle
                : "خطا در دریافت داده‌های حسابداری.";
            ErrorTitleLabel.Text = isOffline
                ? HubServiceMessages.UnavailableTitle
                : HubServiceMessages.UnexpectedTitle;
            ErrorDetailLabel.Text = isOffline
                ? HubServiceMessages.UnavailableSubtitle
                : HubServiceMessages.UnexpectedSubtitle;
            CopyReportButton.Text = "کپی گزارش خطا";
            ErrorStateCard.IsVisible = true;
        }
        finally
        {
            RefreshButton.IsEnabled = true;
        }
    }

    private void RenderData()
    {
        if (_summary is null)
        {
            return;
        }

        var periodName = _activePeriod switch
        {
            AccountingPeriodKind.Week => "این هفته",
            AccountingPeriodKind.Month => "این ماه",
            AccountingPeriodKind.Custom => "کل دوره ثبت‌شده",
            _ => "امروز"
        };

        var periodStats = _stats?.TryGetPeriod(_activePeriod);
        var cumulativeSalesRials = _summary.CardReader.AmountRials +
                                   _summary.CardToCard.AmountRials +
                                   _summary.Cash.AmountRials +
                                   _summary.Credit.AmountRials;
        var cumulativeInvoiceCount = _summary.CardReader.InvoiceCount +
                                     _summary.CardToCard.InvoiceCount +
                                     _summary.Cash.InvoiceCount +
                                     _summary.Credit.InvoiceCount +
                                     _summary.UnrecordedPaymentInvoices;

        SalesKpiTitleLabel.Text = $"فروش {periodName}";
        SalesKpiSubLabel.Text = _activePeriod == AccountingPeriodKind.Custom
            ? "جمع کل رویدادهای قطعی صدور در سرویس کندو (فیلتر بازهٔ دلخواه فعلاً پشتیبانی نمی‌شود)"
            : $"جمع همه‌ی فاکتورهای {periodName}";
        SalesKpiValueLabel.Text = periodStats?.SalesDisplay
            ?? FormattableString.Invariant($"{Math.Max(_summary.ProfitSalesRials, cumulativeSalesRials):N0} ریال");
        ProfitKpiTitleLabel.Text = _activePeriod == AccountingPeriodKind.Today
            ? "سود امروز"
            : "سود کالاهای دارای قیمت خرید";
        ProfitKpiValueLabel.Text = _summary.ProfitDisplay;
        ReceivablesKpiValueLabel.Text = _summary.ReceivablesDisplay;
        ReceivablesKpiSubLabel.Text = _summary.ReceivableInvoiceCount > 0
            ? FormattableString.Invariant($"{_summary.ReceivableInvoiceCount:N0} فاکتور دارای مانده")
            : "فاکتورهای پرداخت‌نشده";
        StockValueKpiValueLabel.Text = _summary.StockValueDisplay;

        PaymentBreakdownTitleLabel.Text = $"فروش {periodName} به تفکیک روش پرداخت";
        if (periodStats is not null)
        {
            OverviewCardReaderLabel.Text = periodStats.CardReader.AmountDisplay;
            OverviewCardToCardLabel.Text = periodStats.CardToCard.AmountDisplay;
            OverviewCashLabel.Text = periodStats.Cash.AmountDisplay;
            OverviewCreditOrUnknownLabel.Text = periodStats.Unknown.AmountDisplay;
        }
        else
        {
            OverviewCardReaderLabel.Text = _summary.CardReader.AmountDisplay;
            OverviewCardToCardLabel.Text = _summary.CardToCard.AmountDisplay;
            OverviewCashLabel.Text = _summary.Cash.AmountDisplay;
            OverviewCreditOrUnknownLabel.Text = _summary.Credit.AmountDisplay;
        }

        UnpricedProfitLabel.Text =
            FormattableString.Invariant($"سود فقط برای کالاهایی حساب می‌شود که قیمت خرید دارند. {_summary.UnpricedProductsCount:N0} کالا قیمت خرید ندارد و در سود نیامده است.");

        RenderProLedger(_summary);
        RenderSalesReport(periodStats, _summary, Math.Max(_summary.ProfitSalesRials, cumulativeSalesRials), cumulativeInvoiceCount);
        RenderReceivables(_summary);
        RenderInventoryValue(_summary);
    }

    private void RenderProLedger(AccountingSummaryView summary)
    {
        ProLedgerRowsStack.Children.Clear();
        ProNoteLabel.Text = $"{summary.ProfessionalNote} سندهای خودکار قابل ویرایش نیستند؛ اصلاح فقط با سند برگشت انجام می‌شود.";

        if (summary.LedgerRows.Count == 0)
        {
            ProLedgerRowsStack.Add(BuildEmptyTableMessage("هنوز سندی در دفتر روزنامه ثبت نشده است."));
            return;
        }

        var dateDisplay = summary.GeneratedJalaliDateDisplay;
        foreach (var row in summary.LedgerRows)
        {
            ProLedgerRowsStack.Add(new BoxView { HeightRequest = 1, Color = StoreSidebarHelper.DividerCream });
            var grid = new Grid
            {
                ColumnDefinitions =
                {
                    new ColumnDefinition(new GridLength(65)),
                    new ColumnDefinition(new GridLength(115)),
                    new ColumnDefinition(new GridLength(2, GridUnitType.Star)),
                    new ColumnDefinition(new GridLength(145)),
                    new ColumnDefinition(new GridLength(145)),
                    new ColumnDefinition(new GridLength(85)),
                },
                Padding = new Thickness(16, 12),
                ColumnSpacing = 8
            };
            grid.Add(new Label { Text = row.SequenceNumber.ToString(), FontFamily = "Vazirmatn-Bold", FontSize = 14, TextColor = StoreSidebarHelper.FieldText, VerticalOptions = LayoutOptions.Center }, 0, 0);
            grid.Add(new Label { Text = dateDisplay, FontFamily = "Vazirmatn", FontSize = 13.5, TextColor = StoreSidebarHelper.SecondaryText, VerticalOptions = LayoutOptions.Center }, 1, 0);
            grid.Add(new Label { Text = row.Account, FontFamily = "Vazirmatn", FontSize = 14, TextColor = StoreSidebarHelper.FieldText, VerticalOptions = LayoutOptions.Center }, 2, 0);
            grid.Add(new Label { Text = row.DebitDisplay, FontFamily = "Vazirmatn-Bold", FontSize = 14, TextColor = StoreSidebarHelper.FieldText, VerticalOptions = LayoutOptions.Center }, 3, 0);
            grid.Add(new Label { Text = row.CreditDisplay, FontFamily = "Vazirmatn-Bold", FontSize = 14, TextColor = StoreSidebarHelper.FieldText, VerticalOptions = LayoutOptions.Center }, 4, 0);

            var badge = new Border
            {
                BackgroundColor = Color.FromArgb(row.SourceBadgeHex),
                StrokeThickness = 0,
                Padding = new Thickness(10, 4),
                HorizontalOptions = LayoutOptions.Start,
                VerticalOptions = LayoutOptions.Center,
                Content = new Label
                {
                    Text = row.SourceBadgeText,
                    FontFamily = "Vazirmatn-Bold",
                    FontSize = 12,
                    TextColor = Colors.White
                }
            };
            StoreSidebarHelper.ApplyRoundedCorners(badge, 6);
            grid.Add(badge, 5, 0);
            ProLedgerRowsStack.Add(grid);
        }
    }

    private void RenderSalesReport(
        AccountingPeriodStats? periodStats,
        AccountingSummaryView summary,
        long cumulativeSalesRials,
        long cumulativeInvoiceCount)
    {
        if (periodStats is not null)
        {
            SrTotalSalesValueLabel.Text = periodStats.SalesDisplay;
            SrInvoiceCountValueLabel.Text = periodStats.InvoiceCountDisplay;
            SrAverageInvoiceValueLabel.Text = periodStats.AverageInvoiceDisplay;
        }
        else
        {
            SrTotalSalesValueLabel.Text = FormattableString.Invariant($"{cumulativeSalesRials:N0} ریال");
            SrInvoiceCountValueLabel.Text = FormattableString.Invariant($"{cumulativeInvoiceCount:N0}");
            var avg = cumulativeInvoiceCount > 0 ? cumulativeSalesRials / cumulativeInvoiceCount : 0;
            SrAverageInvoiceValueLabel.Text = FormattableString.Invariant($"{avg:N0} ریال");
        }

        SrMethodsRowsStack.Children.Clear();
        var methodRows = periodStats is not null
            ? new (string Name, string Amount)[]
            {
                ("کارت‌خوان", periodStats.CardReader.AmountDisplay),
                ("کارت‌به‌کارت", periodStats.CardToCard.AmountDisplay),
                ("نقدی", periodStats.Cash.AmountDisplay),
                ("نسیه (کل دوره)", summary.Credit.AmountDisplay),
            }
            : new (string Name, string Amount)[]
            {
                ("کارت‌خوان", summary.CardReader.AmountDisplay),
                ("کارت‌به‌کارت", summary.CardToCard.AmountDisplay),
                ("نقدی", summary.Cash.AmountDisplay),
                ("نسیه", summary.Credit.AmountDisplay),
            };

        foreach (var (name, amount) in methodRows)
        {
            SrMethodsRowsStack.Add(new BoxView { HeightRequest = 1, Color = StoreSidebarHelper.DividerCream });
            var row = new Grid
            {
                ColumnDefinitions =
                {
                    new ColumnDefinition(GridLength.Star),
                    new ColumnDefinition(new GridLength(180))
                },
                Padding = new Thickness(16, 12)
            };
            row.Add(new Label { Text = name, FontFamily = "Vazirmatn", FontSize = 15, TextColor = StoreSidebarHelper.FieldText }, 0, 0);
            row.Add(new Label { Text = amount, FontFamily = "Vazirmatn-Bold", FontSize = 15, TextColor = StoreSidebarHelper.FieldText }, 1, 0);
            SrMethodsRowsStack.Add(row);
        }

        SrTopProductsRowsStack.Children.Clear();
        if (_topProducts.Count == 0)
        {
            SrTopProductsRowsStack.Add(BuildEmptyTableMessage(
                "گزارش خلاصهٔ سرویس کندو فقط جمع کل و روش‌های پرداخت را برمی‌گرداند؛ وقتی فهرست اقلام فاکتور در دسترس باشد، پرفروش‌ترین کالاها نمایش داده می‌شود."));
            return;
        }

        foreach (var item in _topProducts)
        {
            SrTopProductsRowsStack.Add(new BoxView { HeightRequest = 1, Color = StoreSidebarHelper.DividerCream });
            var prodRow = new Grid
            {
                ColumnDefinitions =
                {
                    new ColumnDefinition(new GridLength(2, GridUnitType.Star)),
                    new ColumnDefinition(new GridLength(120)),
                    new ColumnDefinition(new GridLength(160)),
                },
                Padding = new Thickness(16, 12)
            };
            prodRow.Add(new Label { Text = item.ProductName, FontFamily = "Vazirmatn-Bold", FontSize = 14, TextColor = StoreSidebarHelper.FieldText }, 0, 0);
            prodRow.Add(new Label { Text = item.QuantityDisplay, FontFamily = "Vazirmatn", FontSize = 14, TextColor = StoreSidebarHelper.FieldText }, 1, 0);
            prodRow.Add(new Label { Text = item.AmountDisplay, FontFamily = "Vazirmatn-Bold", FontSize = 14, TextColor = StoreSidebarHelper.StatusGreen }, 2, 0);
            SrTopProductsRowsStack.Add(prodRow);
        }
    }

    private void RenderReceivables(AccountingSummaryView summary)
    {
        RecTotalValueLabel.Text = summary.ReceivablesDisplay;
        RecSubNoteLabel.Text = summary.UnrecordedReceivableInvoices > 0
            ? FormattableString.Invariant($"{summary.ReceivableInvoiceCount:N0} فاکتور دارای طلب ثبت‌شده · {summary.UnrecordedReceivableInvoices:N0} فاکتور بدون ماندهٔ ثبت‌شده")
            : FormattableString.Invariant($"{summary.ReceivableInvoiceCount:N0} فاکتور دارای طلب");

        RecRowsStack.Children.Clear();
        if (_customers.Count == 0)
        {
            RecRowsStack.Add(BuildEmptyTableMessage(
                summary.ReceivableOutstandingRials > 0
                    ? "جمع طلب در سرویس کندو ثبت شده است؛ فهرست تفکیکی بدهکاران هنوز در سرویس کندو فعال نیست."
                    : "طلب باز از مشتری‌ها وجود ندارد."));
            return;
        }

        foreach (var cust in _customers)
        {
            RecRowsStack.Add(new BoxView { HeightRequest = 1, Color = StoreSidebarHelper.DividerCream });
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
            grid.Add(new Label { Text = cust.Name, FontFamily = "Vazirmatn-Bold", FontSize = 14, TextColor = StoreSidebarHelper.FieldText, VerticalOptions = LayoutOptions.Center }, 0, 0);
            grid.Add(new Label { Text = cust.Phone, FontFamily = "Vazirmatn", FontSize = 14, TextColor = StoreSidebarHelper.SecondaryText, VerticalOptions = LayoutOptions.Center }, 1, 0);
            grid.Add(new Label { Text = cust.OutstandingDisplay, FontFamily = "Vazirmatn-Bold", FontSize = 14, TextColor = StoreSidebarHelper.StatusReview, VerticalOptions = LayoutOptions.Center }, 2, 0);
            grid.Add(new Label { Text = cust.OldestUnpaidDisplay, FontFamily = "Vazirmatn", FontSize = 14, TextColor = StoreSidebarHelper.SecondaryText, VerticalOptions = LayoutOptions.Center }, 3, 0);

            var settleBtn = new Button
            {
                Text = "ثبت پرداخت",
                FontFamily = "Vazirmatn",
                FontSize = 13,
                BackgroundColor = StoreSidebarHelper.WaxSurface,
                TextColor = StoreSidebarHelper.FieldText,
                CornerRadius = 16,
                MinimumHeightRequest = 36,
                Padding = new Thickness(12, 4)
            };
            settleBtn.Clicked += async (_, _) =>
            {
                await KandooDialog.ShowAsync(this, "ثبت پرداخت", "ثبت تسویهٔ نسیه روی فاکتور هنوز مسیر اختصاصی در سرویس کندو ندارد.", "متوجه شدم");
            };
            grid.Add(settleBtn, 4, 0);
            RecRowsStack.Add(grid);
        }
    }

    private void RenderInventoryValue(AccountingSummaryView summary)
    {
        InvTotalValueLabel.Text = summary.StockValueDisplay;
        InvUnpricedCountLabel.Text = FormattableString.Invariant($"{summary.UnpricedProductsCount:N0}");

        InvGroupRowsStack.Children.Clear();
        var byGroup = HubAccountingDataSource.SummarizeStockByGroup(_products, _groupNamesById);
        if (byGroup.Count == 0)
        {
            InvGroupRowsStack.Add(BuildEmptyTableMessage("کالای دارای قیمت خرید و موجودی تأییدشده یافت نشد."));
            return;
        }

        foreach (var group in byGroup)
        {
            InvGroupRowsStack.Add(new BoxView { HeightRequest = 1, Color = StoreSidebarHelper.DividerCream });
            var row = new Grid
            {
                ColumnDefinitions =
                {
                    new ColumnDefinition(new GridLength(2, GridUnitType.Star)),
                    new ColumnDefinition(new GridLength(120)),
                    new ColumnDefinition(new GridLength(160)),
                },
                Padding = new Thickness(16, 12)
            };
            row.Add(new Label { Text = group.GroupName, FontFamily = "Vazirmatn-Bold", FontSize = 14, TextColor = StoreSidebarHelper.FieldText }, 0, 0);
            row.Add(new Label { Text = FormattableString.Invariant($"{group.ProductCount:N0}"), FontFamily = "Vazirmatn", FontSize = 14, TextColor = StoreSidebarHelper.FieldText }, 1, 0);
            row.Add(new Label { Text = group.ValueDisplay, FontFamily = "Vazirmatn-Bold", FontSize = 14, TextColor = StoreSidebarHelper.StatusGreen }, 2, 0);
            InvGroupRowsStack.Add(row);
        }
    }

    private static View BuildEmptyTableMessage(string message) => new Label
    {
        Text = message,
        FontFamily = "Vazirmatn",
        FontSize = 14,
        TextColor = StoreSidebarHelper.SecondaryText,
        Padding = new Thickness(16, 18),
        HorizontalTextAlignment = TextAlignment.Center
    };

    private static bool HasValidSettings(HubConnectionSettings? settings) =>
        settings is not null &&
        !string.IsNullOrWhiteSpace(settings.BaseUrl) &&
        settings.StoreId != Guid.Empty &&
        !string.IsNullOrWhiteSpace(settings.SessionToken);

    private static bool IsExpected(Exception exception) => exception is ArgumentException or
        FormatException or HttpRequestException or JsonException or InvalidOperationException or
        TaskCanceledException or CryptographicException;
}
