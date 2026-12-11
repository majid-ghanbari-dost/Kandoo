using Kandoo.App.Logic;

namespace Kandoo.App;

/// <summary>
/// Customer invoice detail (C-97: Customer-Invoice-Detail board). Recorded values
/// only; unrecorded fields become explicit data gaps (same honesty policy as the
/// PHP customer web page — remaining_balance as recorded, never computed).
/// </summary>
public partial class CustomerInvoiceDetailPage : ContentPage
{
    private readonly CustomerSessionStore _sessions = new();
    private CustomerLocalConfig _config = CustomerLocalConfig.Load();
    private readonly string _storeId;
    private readonly string _invoiceId;
    private CustomerInvoiceDetail? _detail;

    public CustomerInvoiceDetailPage(string storeId, string storeName, string invoiceId, long displayNumber)
    {
        _storeId = storeId;
        _invoiceId = invoiceId;
        InitializeComponent();
        KandooTopBar.Attach(this);
        CustomerScreenTheme.ApplyCurrent(this);
        HeaderTitle.Text = CustomerInvoicesViewBuilder.CardTitle(displayNumber);
        StoreNameLabel.Text = storeName;
        // M-025 §4 parity: the actions come from the shared error component verbatim.
        RetryButton.Text = HubServiceMessages.RetryLabel;
        CopyReportButton.Text = HubServiceMessages.CopyReportLabel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        CustomerScreenTheme.ApplyCurrent(this);
        if (Application.Current is Application app)
            app.RequestedThemeChanged += OnRequestedThemeChanged;
        if (CustomerScreenCaptureContext.IsActive)
        {
            // Capture mode (Decision 30 pattern): explicit synthetic state for the real
            // screenshot pipeline — no session, no network. Placed directly or via the
            // UIA-tapped card; the CI script screenshots this page.
            Render(CustomerScreenCaptureContext.SyntheticDetail());
            return;
        }
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        var session = _sessions.Load();
        if (session is not { IsLoggedIn: true })
        {
            StatusLabel.Text = "ورود مشتری لازم است.";
            return;
        }

        StatusLabel.Text = "در حال بارگذاری فاکتور…";
        try
        {
            using var client = NewClient();
            var result = await client.GetInvoiceAsync(session.SessionToken, _storeId, _invoiceId);
            if (CustomerSessionPolicy.ShouldClearSession(result))
            {
                // Session expiry (backlog item 2): same path as the invoices list —
                // forget the session (device id stays remembered) and fall back to the
                // list page, whose login gate opens the login board (Q-C97-02).
                _sessions.ClearSession();
                await Navigation.PopAsync();
                return;
            }

            if (!result.IsSuccess || result.Value is null)
            {
                if (result.Status == CustomerApiStatus.NotFound)
                {
                    // No retry: a missing invoice is a settled answer, not a connection
                    // failure (Decision 48 honesty — the rows show as data gaps).
                    HideConnectionActions();
                    StatusLabel.Text = "فاکتور یافت نشد.";
                }
                else
                {
                    StatusLabel.Text = "در حال حاضر ارتباط با سرور ممکن نیست.";
                    ShowConnectionActions(null, LoadAsync);
                }
                return;
            }

            // M-021 (R-028 §2 row 2): a declined-number invoice is never visible in the
            // customer app — if the projection ever leaks one, show the same settled answer
            // as a missing invoice (recorded-values honesty; never a raw error).
            if (!CustomerVisibilityGuard.IsVisible(result.Value.Invoice))
            {
                HideConnectionActions();
                StatusLabel.Text = "فاکتور یافت نشد.";
                return;
            }

            _detail = result.Value.Invoice;
            HideConnectionActions();
            StatusLabel.Text = string.Empty;
            Render(CustomerInvoiceDetailViewBuilder.Build(_detail));
        }
        catch (Exception ex)
        {
            StatusLabel.Text = "در حال حاضر ارتباط با سرور ممکن نیست.";
            ShowConnectionActions(ex, LoadAsync);
        }
    }

    // M-025 §4 parity: connection failure shows only the ruled sentence plus retry; the
    // technical detail (exception, endpoint) is captured here and surfaces only through the
    // «کپی گزارش خطا» action — never on screen, no raw errors, ports, or tokens.
    private Exception? _lastConnectionError;
    private Func<Task>? _retryAction;

    private void ShowConnectionActions(Exception? error, Func<Task> retry)
    {
        _lastConnectionError = error;
        _retryAction = retry;
        ConnectionActionsRow.IsVisible = true;
    }

    private void HideConnectionActions() => ConnectionActionsRow.IsVisible = false;

    private async void OnRetryConnectionClicked(object? sender, EventArgs e)
    {
        HideConnectionActions();
        if (_retryAction is { } retry)
            await retry();
    }

    private async void OnCopyErrorReportClicked(object? sender, EventArgs e)
    {
        var report = CustomerErrorReport.Build("customer-invoice-detail", _config.ApiBaseUrl, _lastConnectionError);
        try
        {
            await Clipboard.Default.SetTextAsync(report);
            StatusLabel.Text = HubServiceMessages.CopyReportSucceeded;
        }
        catch (Exception)
        {
            StatusLabel.Text = HubServiceMessages.CopyReportFailed;
        }
    }

    private void Render(CustomerInvoiceDetailViewState state)
    {
        StoreNameLabel.Text = state.StoreName;
        HeaderTitle.Text = state.HeaderTitle;
        DateValue.Text = state.DateText;

        if (state.BuyerText is not null)
        {
            BuyerRow.IsVisible = true;
            BuyerValue.Text = state.BuyerText;
        }
        else
        {
            BuyerRow.IsVisible = false;
        }

        ItemsList.Clear();
        foreach (var item in state.Items)
        {
            var row = new Grid { ColumnDefinitions = new ColumnDefinitionCollection { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }, ColumnSpacing = 12 };
            // Board item rows: the name is ink (not muted) at the inherited 16px.
            var title = new Label { Style = (Style)Resources["ItemTextStyle"] };
            title.Text = item.Title;
            var left = new VerticalStackLayout { Spacing = 2 };
            left.Children.Add(title);
            // M-028 §3/§5 parity: identity parts + digit tag + barcode lines under the name —
            // only when recorded on the item (recorded-values honesty).
            if (item.MetaLines is { Count: > 0 })
            {
                foreach (var meta in item.MetaLines)
                {
                    var metaLabel = new Label { Style = (Style)Resources["RowLabelStyle"] };
                    metaLabel.Text = meta;
                    left.Children.Add(metaLabel);
                }
            }
            var amount = new Label { Style = (Style)Resources["RowValueStyle"] };
            amount.Text = item.AmountText;
            row.Add(left, 0, 0);
            row.Add(amount, 1, 0);
            ItemsList.Add(row);
        }

        if (state.Items.Count == 0)
        {
            ItemsList.Add(new Label { Style = (Style)Resources["RowLabelStyle"], Text = "—" });
        }

        PayableValue.Text = state.PayableText;

        PaymentsList.Clear();
        foreach (var payment in state.Payments)
        {
            var row = new Grid { ColumnDefinitions = new ColumnDefinitionCollection { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }, ColumnSpacing = 12 };
            var method = new Label { Style = (Style)Resources["RowLabelStyle"] };
            method.Text = payment.MethodText;
            var amount = new Label { Style = (Style)Resources["RowValueStyle"] };
            amount.Text = payment.AmountText;
            row.Add(method, 0, 0);
            row.Add(amount, 1, 0);
            PaymentsList.Add(row);
        }

        // مانده باقی‌مانده (ثبت‌شده) — only when recorded, never computed.
        if (state.BalanceText is not null)
        {
            BalanceRow.IsVisible = true;
            BalanceValue.Text = state.BalanceText;
        }
        else
        {
            BalanceRow.IsVisible = false;
        }

        if (state.HasDataGaps)
        {
            GapsCard.IsVisible = true;
            GapsTitle.Text = CustomerInvoiceDetailViewBuilder.GapSectionTitle;
            GapsList.Clear();
            foreach (var gap in state.DataGaps)
            {
                var line = new Label { Style = (Style)Resources["RowLabelStyle"] };
                line.Text = gap;
                GapsList.Add(line);
            }

            var closing = new Label { Style = (Style)Resources["RowLabelStyle"] };
            closing.Text = CustomerInvoiceDetailViewBuilder.GapClosing;
            GapsList.Add(closing);
        }
        else
        {
            GapsCard.IsVisible = false;
        }
    }

    private async void OnRoleChipTapped(object? sender, TappedEventArgs e) => await SwitchAccountAsync();

    private async void OnRoleChipDoubleTapped(object? sender, TappedEventArgs e) => await EditLanUrlAsync();

    /// <summary>
    /// Logout / switch account (backlog item 2) — interim identity-chip affordance
    /// (Q-C97-02): best-effort P-31 revoke, ClearSession keeps the device id, then back
    /// to the invoices page whose login gate opens the login board.
    /// </summary>
    private async Task SwitchAccountAsync()
    {
        var session = _sessions.Load();
        if (session?.SessionToken is { } token)
        {
            try
            {
                using var client = NewClient();
                await client.LogoutAsync(token);
            }
            catch (Exception)
            {
                // Best-effort server revoke; local logout must never block (M-014).
            }
        }

        _sessions.ClearSession();
        await Navigation.PopAsync();
    }

    /// <summary>
    /// LAN URL setting in the demo profile (backlog item 3): double-tap on the identity
    /// chip opens the LanUrlPrompt dialog editing api_base_url of kandoo.customer-config.json — the file IS the setting
    /// (Decision 47). Demo-only tooling until PM records its designed home (Q-C97-02).
    /// </summary>
    private async Task EditLanUrlAsync()
    {
        var url = await LanUrlPrompt.ShowAsync(Navigation, _config.ApiBaseUrl);
        if (string.IsNullOrWhiteSpace(url))
        {
            return;
        }

        _config = new CustomerLocalConfig(url, _config.TelegramUrl);
        _config.Save();
        await LoadAsync();
    }

    private async void OnBackClicked(object? sender, EventArgs e) => await GoBackToParentAsync();

    private async void OnInvoicesTabTapped(object? sender, TappedEventArgs e) => await GoBackToParentAsync();

    /// <summary>
    /// M-031 §2 phone half: back is parent-based, not history-based — this sub-page
    /// returns to the page that opened it (its parent, the invoices list) through one
    /// path used by the in-page control and the system back gesture alike. The parent
    /// restores its own state (search text, selection, scroll) when it re-appears.
    /// </summary>
    private async Task GoBackToParentAsync()
    {
        if (CustomerBackNavigation.BackGoesToParent(Navigation.NavigationStack.Count))
        {
            await Navigation.PopAsync();
        }
    }

    /// <summary>System back gesture = the same parent-based rule as the in-page control.</summary>
    protected override bool OnBackButtonPressed()
    {
        _ = GoBackToParentAsync();
        return true; // handled: parent-based navigation, never the platform default
    }

    private async void OnRolesTabTapped(object? sender, TappedEventArgs e)
    {
        var profiles = new PreferencesUserProfileStore();
        var current = profiles.Load();
        await Navigation.PushModalAsync(new RoleSelectionPage(profiles, current));
    }

    private async void OnCallStoreClicked(object? sender, EventArgs e)
    {
        // The P-31 projection records no store phone — say so instead of inventing one.
        StatusLabel.Text = "شماره‌ی تماس فروشگاه در داده صدور این فاکتور ثبت نشده است.";
        await Task.CompletedTask;
    }

    private async void OnSaveInvoiceClicked(object? sender, EventArgs e)
    {
        if (_detail is null)
        {
            return;
        }

        var state = CustomerInvoiceDetailViewBuilder.Build(_detail);
        var lines = new List<string>
        {
            "فاکتور دیجیتال کندو",
            $"فروشگاه: {state.StoreName}",
            $"شماره‌ی فاکتور: {state.HeaderTitle}",
            $"تاریخ: {state.DateText}",
        };
        if (state.BuyerText is not null)
        {
            lines.Add($"خریدار: {state.BuyerText}");
        }

        lines.Add("اقلام:");
        foreach (var item in state.Items)
        {
            lines.Add($"- {item.Title} — {item.AmountText}");
        }

        lines.Add($"قابل پرداخت: {state.PayableText}");
        foreach (var payment in state.Payments)
        {
            lines.Add($"{payment.MethodText}: {payment.AmountText}");
        }

        if (state.BalanceText is not null)
        {
            lines.Add($"{CustomerInvoiceDetailViewBuilder.RecordedBalanceLabel} {state.BalanceText}");
        }

        if (state.HasDataGaps)
        {
            lines.Add(string.Empty);
            lines.Add(CustomerInvoiceDetailViewBuilder.GapSectionTitle);
            foreach (var gap in state.DataGaps)
            {
                lines.Add($"- {gap}");
            }

            lines.Add(CustomerInvoiceDetailViewBuilder.GapClosing);
        }

        try
        {
            await Share.Default.RequestAsync(new ShareTextRequest
            {
                Title = state.HeaderTitle,
                Text = string.Join(Environment.NewLine, lines),
            });
        }
        catch (Exception)
        {
            StatusLabel.Text = "ذخیره‌ی فاکتور انجام نشد.";
        }
    }

    private CustomerApiClient NewClient()
    {
        var device = _sessions.LoadOrCreateDevice();
        try
        {
            return new CustomerApiClient(_config.ApiBaseUrl, device.DeviceId);
        }
        catch (ArgumentException)
        {
            return new CustomerApiClient(CustomerApiClient.DefaultBaseUrl, device.DeviceId);
        }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        if (Application.Current is Application app)
            app.RequestedThemeChanged -= OnRequestedThemeChanged;
    }

    private void OnRequestedThemeChanged(object? sender, AppThemeChangedEventArgs e) =>
        CustomerScreenTheme.ApplyCurrent(this);
}
