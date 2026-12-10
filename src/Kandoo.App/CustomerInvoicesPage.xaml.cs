using Kandoo.App.Logic;
using Microsoft.Maui.Controls.Shapes;

namespace Kandoo.App;

/// <summary>
/// Customer «فاکتورهای من» (C-97: Customer-Invoices-v2 + Customer-Empty +
/// Customer-New-Banner). Invoices grouped per store with badges, search and the
/// new-invoice banner; bottom nav with the role switch («نقش‌ها»). Talks to the
/// PHP Cloud customer API through CustomerApiClient (P-31 accepted contract).
/// </summary>
public partial class CustomerInvoicesPage : ContentPage
{
    private readonly CustomerSessionStore _sessions = new();
    private readonly CustomerSeenInvoicesStore _seen = new();
    private CustomerLocalConfig _config = CustomerLocalConfig.Load();
    private CustomerSessionRecord? _session;
    private CustomerInvoicesResponse? _response;

    // M-031 §2 phone half: parent state restored after returning from the detail sub-page —
    // selected row (the invoice just viewed) and the list scroll offset. Search text and
    // filters live in the controls themselves and survive navigation untouched.
    private string? _selectedInvoiceId;
    private double _pendingScrollY;
    private bool _loginAutoShown;

    public CustomerInvoicesPage()
    {
        InitializeComponent();
        KandooTopBar.Attach(this);
        CustomerScreenTheme.ApplyCurrent(this);
        var gateTap = new TapGestureRecognizer();
        gateTap.Tapped += OnGateStatusTapped;
        StatusLabel.GestureRecognizers.Add(gateTap);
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
            // Capture mode (Decision 30 pattern): explicit synthetic rows for the real
            // screenshot pipeline — no session, no network. The UIA capture script places
            // and screenshots this page; the card tap navigates with the real handler.
            Render(CustomerScreenCaptureContext.Placement switch
            {
                CustomerCaptureScreen.InvoicesEmpty => CustomerScreenCaptureContext.SyntheticEmptyState(),
                CustomerCaptureScreen.InvoicesBanner => CustomerScreenCaptureContext.SyntheticBannerState(),
                _ => CustomerScreenCaptureContext.SyntheticInvoicesState()
            });
            return;
        }
        _session = _sessions.Load();
        if (_session is not { IsLoggedIn: true })
        {
            StatusLabel.Text = "ورود مشتری لازم است.";
            // M-031 §2: leaving the login form returns to THIS gate; auto-open login only
            // once so the parent-based leave has a parent to land on. Tapping the gate
            // line re-opens login (below).
            if (!_loginAutoShown)
            {
                _loginAutoShown = true;
                await ShowLoginAsync();
            }
            return;
        }

        await LoadAsync();
        await RestoreListStateAsync();
    }

    /// <summary>M-031 §2: restore the list scroll offset saved when a row was opened.</summary>
    private async Task RestoreListStateAsync()
    {
        if (_pendingScrollY <= 0)
        {
            return;
        }

        var y = _pendingScrollY;
        _pendingScrollY = 0;
        // Let the re-rendered list lay out before scrolling back to the saved offset.
        await Task.Delay(50);
        await InvoicesScroll.ScrollToAsync(0, y, false);
    }

    private async Task LoadAsync()
    {
        if (_session is not { IsLoggedIn: true })
        {
            return;
        }

        StatusLabel.Text = "در حال بارگذاری فاکتورها…";
        try
        {
            using var client = NewClient();
            var result = await client.ListInvoicesAsync(_session!.SessionToken);
            if (CustomerSessionPolicy.ShouldClearSession(result))
            {
                // Session expiry (backlog item 2): forget the session — the device id
                // stays remembered — and return to the login board. No extra copy: the
                // login board is the designed surface for a missing session (Q-C97-02).
                _sessions.ClearSession();
                _session = null;
                StatusLabel.Text = string.Empty;
                await ShowLoginAsync();
                return;
            }

            if (!result.IsSuccess || result.Value is null)
            {
                StatusLabel.Text = "در حال حاضر ارتباط با سرور ممکن نیست.";
                ShowConnectionActions(null, LoadAsync);
                return;
            }

            _response = result.Value;
            HideConnectionActions();
            StatusLabel.Text = string.Empty;
            Render();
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
        var report = CustomerErrorReport.Build("customer-invoices", _config.ApiBaseUrl, _lastConnectionError);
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

    private void Render() => Render(CustomerInvoicesViewBuilder.Build(_response, SearchEntry.Text, _seen.Load()));

    private void Render(CustomerInvoicesViewState state)
    {
        // Customer-New-Banner
        if (state.NewInvoiceBanner is not null)
        {
            BannerStoreName.Text = $" از {state.NewInvoiceBanner.StoreName}";
            NewInvoiceBanner.BindingContext = state.NewInvoiceBanner;
            NewInvoiceBanner.IsVisible = true;
        }
        else
        {
            NewInvoiceBanner.IsVisible = false;
        }

        // Cards grouped per store
        InvoicesList.Clear();
        foreach (var store in state.Stores)
        {
            var header = new Label { Style = (Style)Resources["StoreHeaderStyle"] };
            header.Text = store.StoreName;
            InvoicesList.Add(header);

            foreach (var invoice in store.Invoices)
            {
                InvoicesList.Add(BuildCard(invoice));
            }
        }

        // Customer-Empty state
        EmptyState.IsVisible = state.IsEmpty;
    }

    private Border BuildCard(CustomerInvoiceCard invoice)
    {
        var card = new Border
        {
            Padding = new Thickness(16),
            Stroke = Colors.Transparent,
        };
        // M-031 §2: the row that was open stays selected after returning to the parent.
        // Honey is the same token in both themes (CustomerScreenPalette pins the pair).
        if (_selectedInvoiceId is not null && invoice.InvoiceId == _selectedInvoiceId)
        {
            card.Stroke = Color.FromArgb(CustomerScreenPalette.Light.HoneyHex);
            card.StrokeThickness = 2;
        }
        card.SetDynamicResource(VisualElement.BackgroundColorProperty, CustomerScreenTheme.KeyCard);
        card.StrokeShape = new RoundRectangle { CornerRadius = 16 };
        var tap = new TapGestureRecognizer();
        var captured = invoice;
        tap.Tapped += async (sender, args) => await OpenInvoiceAsync(captured);
        card.GestureRecognizers.Add(tap);

        var body = new VerticalStackLayout { Spacing = 10 };

        // Row 1: «فاکتور ۱۴۰۲۵» + badge chip
        var top = new Grid { ColumnDefinitions = new ColumnDefinitionCollection { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) } };
        var title = new Label { Style = (Style)Resources["CardTitleStyle"] };
        title.Text = CustomerInvoicesViewBuilder.CardTitle(invoice.DisplayNumber);
        top.Add(title, 0, 0);
        if (invoice.BadgeText is not null)
        {
            var chip = new Border
            {
                Padding = new Thickness(11, 4),
                Stroke = Colors.Transparent,
            };
            // Badge surfaces: «جدید» = ink chip (theme pair CS.Chip*); Paid/other badges keep
            // their approved constant colors in both themes (UiThemePalette badge hexes are
            // identical light/dark).
            if (invoice.Badge == CustomerBadgeKind.New)
                chip.SetDynamicResource(VisualElement.BackgroundColorProperty, CustomerScreenTheme.KeyChipSurface);
            else if (invoice.Badge == CustomerBadgeKind.Paid)
                chip.BackgroundColor = Color.FromArgb(UiThemePalette.Light.GreenBadgeHex);
            else
                chip.BackgroundColor = Color.FromArgb(UiThemePalette.Light.ReviewBadgeHex);
            chip.StrokeShape = new RoundRectangle { CornerRadius = 999 };
            var chipLabel = new Label
            {
                Text = invoice.BadgeText,
                FontFamily = (string)Application.Current!.Resources["FontFamilyBold"],
                FontSize = 12.5,
            };
            chipLabel.SetDynamicResource(Label.TextColorProperty, CustomerScreenTheme.KeyChipText);
            chip.Content = chipLabel;
            top.Add(chip, 1, 0);
        }

        body.Add(top);

        // Row 2: date
        if (invoice.DateText is not null)
        {
            var date = new Label { Style = (Style)Resources["CardDateStyle"] };
            date.Text = invoice.DateText;
            body.Add(date);
        }

        // Row 3: amount + unit (board: «۱۲۰٬۰۰۰» big + «تومان» caption)
        if (invoice.AmountText is not null)
        {
            var splitAt = invoice.AmountText.LastIndexOf(' ');
            var amountRow = new Grid { ColumnDefinitions = new ColumnDefinitionCollection { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Auto) } };
            var amount = new Label { Style = (Style)Resources["BigAmountStyle"] };
            amount.Text = splitAt > 0 ? invoice.AmountText[..splitAt] : invoice.AmountText;
            var unit = new Label { Style = (Style)Resources["CardDateStyle"] };
            unit.Text = splitAt > 0 ? invoice.AmountText[(splitAt + 1)..] : string.Empty;
            unit.VerticalOptions = LayoutOptions.End;
            amountRow.Add(amount, 0, 0);
            amountRow.Add(unit, 1, 0);
            amountRow.ColumnSpacing = 8;
            body.Add(amountRow);
        }

        card.Content = body;
        return card;
    }

    private async Task OpenInvoiceAsync(CustomerInvoiceCard invoice)
    {
        _seen.MarkSeen(invoice.InvoiceId);
        // M-031 §2: remember what was open and where the list was, so back from the
        // sub-page restores the parent exactly as it was (selected row + scroll).
        _selectedInvoiceId = invoice.InvoiceId;
        _pendingScrollY = InvoicesScroll.ScrollY;
        await Navigation.PushAsync(new CustomerInvoiceDetailPage(
            invoice.StoreId,
            invoice.StoreName,
            invoice.InvoiceId,
            invoice.DisplayNumber));
        Render();
    }

    private async void OnBannerTapped(object? sender, TappedEventArgs e)
    {
        if (NewInvoiceBanner.BindingContext is CustomerInvoiceCard card)
        {
            await OpenInvoiceAsync(card);
        }
    }

    private void OnSearchChanged(object? sender, TextChangedEventArgs e) => Render();

    /// <summary>
    /// M-031 §2 phone half: back on Home. Over a modal (the store workspace opened this
    /// panel) it closes to its parent; as the app root it leaves the app — same rule for
    /// the system back gesture and the in-page control (the chrome back is hidden here).
    /// </summary>
    protected override bool OnBackButtonPressed()
    {
        switch (CustomerBackNavigation.BackOnHome(homeIsModal: Navigation.ModalStack.Count > 0))
        {
            case CustomerBackNavigation.HomeBackAction.CloseToParent:
                _ = Navigation.PopModalAsync();
                return true;
            case CustomerBackNavigation.HomeBackAction.LeaveApp:
            default:
                return false; // platform default: leave the app (phone ruling)
        }
    }

    private async void OnRolesTabTapped(object? sender, TappedEventArgs e)
    {
        // Role switch (C-92): the «نقش‌ها» tab opens role selection; the app then
        // routes to the chosen role's home (RoleStart / RoleSelectionPage.Select).
        var profiles = new PreferencesUserProfileStore();
        var current = profiles.Load();
        await Navigation.PushModalAsync(new RoleSelectionPage(profiles, current));
    }

    /// <summary>Gate line tap: re-open login from the logged-out Home (M-031 §2).</summary>
    private async void OnGateStatusTapped(object? sender, TappedEventArgs e)
    {
        if (_session is not { IsLoggedIn: true })
        {
            _loginAutoShown = true;
            await ShowLoginAsync();
        }
    }

    /// <summary>Open the login board once (Customer-Login-v2 OTP page) as a modal.</summary>
    private async Task ShowLoginAsync()
    {
        if (Navigation.ModalStack.OfType<CustomerOtpPage>().Any())
        {
            return;
        }

        await Navigation.PushModalAsync(new CustomerOtpPage());
    }

    private async void OnRoleChipTapped(object? sender, TappedEventArgs e) => await SwitchAccountAsync();

    private async void OnRoleChipDoubleTapped(object? sender, TappedEventArgs e) => await EditLanUrlAsync();

    /// <summary>
    /// Backlog item 2 «logout / switch account»: no board shows a logout control, so the
    /// interim affordance is a tap on the identity chip (Q-C97-02). Revoke best-effort
    /// per P-31 (DELETE /v1/customer/session), then clear the session — the device id
    /// stays remembered («Device remembered») — and open the login board.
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
        _session = null;
        StatusLabel.Text = string.Empty;
        await ShowLoginAsync();
    }

    /// <summary>
    /// Backlog item 3 «LAN URL setting» in the demo profile: double-tap on the identity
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
        if (_session is { IsLoggedIn: true })
        {
            await LoadAsync();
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
