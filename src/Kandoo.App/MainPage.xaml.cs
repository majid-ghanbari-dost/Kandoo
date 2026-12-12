using System.Security.Cryptography;
using System.Text.Json;

using Kandoo.App.Logic;

namespace Kandoo.App;

public partial class MainPage : ContentPage
{
    private static readonly Color CardWhite = Color.FromArgb("#FFFFFF");
    private static readonly Color DarkCard = Color.FromArgb("#2A221C");
    private static readonly Color InkColor = Color.FromArgb("#2B1D0E");
    private static readonly Color DarkTextColor = Color.FromArgb("#F4EBDD");
    private static readonly Color MutedDeepColor = Color.FromArgb("#5A4630");
    private static readonly Color DarkMutedColor = Color.FromArgb("#B9AC93");
    private static readonly Color DividerColor = Color.FromArgb("#F0E4C2");
    private static readonly Color DarkDividerColor = Color.FromArgb("#3D3225");
    private static readonly Color ReviewBadge = Color.FromArgb("#9A3B0A");
    private static readonly Color GreenBadge = Color.FromArgb("#256B43");
    private static readonly Color WaxColor = Color.FromArgb("#F5E9C8");
    private static readonly Color CreamColor = Color.FromArgb("#FFF8E7");
    private static readonly Color HoneyColor = Color.FromArgb("#F2A900");
    private static readonly Color AmountLight = Color.FromArgb("#256B43");
    private static readonly Color AmountDark = Color.FromArgb("#6FD096");

    private static bool IsDark => KandooTheme.Current() == AppTheme.Dark;
    private static Color CardBackground => IsDark ? DarkCard : CardWhite;
    private static Color CardText => IsDark ? DarkTextColor : InkColor;
    private static Color CardMuted => IsDark ? DarkMutedColor : MutedDeepColor;
    private static Color CardDivider => IsDark ? DarkDividerColor : DividerColor;
    private static Color AmountColor => IsDark ? AmountDark : AmountLight;

    private readonly HttpClient _httpClient = new();
    private readonly ReviewQueueCoordinator _coordinator;
    private readonly IUserProfileStore _profiles;
    private readonly LocalUserProfile _profile;
    private readonly SharedTokenFile _tokenFile = new();
    private bool _initialLoadComplete;
    private string? _lastError;

    public MainPage(LocalUserProfile profile, IUserProfileStore profiles)
    {
        _profile = profile ?? throw new ArgumentNullException(nameof(profile));
        _profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
        InitializeComponent();
#if ANDROID
        AndroidAppVersionLabel.Text = $"نسخهٔ {AppInfo.Current.VersionString} ({AppInfo.Current.BuildString})";
        AndroidAppVersionLabel.IsVisible = true;
        PairingSection.IsVisible = true;
        if (_profile.Role is AppUserRole.Store or AppUserRole.Both)
        {
            AndroidStorePhoneChrome.AttachBottomNavigation(this, ResolveStoreSettings, AndroidStoreTab.Review, isHome: true, isTopLevel: false);
        }

        AndroidStoreOfflineBanner.Attach(this, LoadQueueAsync);
#endif
        _coordinator = new ReviewQueueCoordinator(
            new FakeReviewQueueDataSource(),
            settings => new HubReviewQueueDataSource(_httpClient, settings));
        if (ReviewModeStore.ShouldRunReal())
        {
            _coordinator.UseReal();
        }

        StoreSidebarHelper.AttachSidebar(
            this,
            SidebarHost,
            StoreSidebarSection.Home,
            ResolveStoreSettings);

        UpdateRolePresentation();
        UpdateActionButtonState();
        UpdateDemoPresentation();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_profile.Role == AppUserRole.Customer)
        {
            return;
        }

        if (_initialLoadComplete)
        {
            return;
        }

        _initialLoadComplete = true;
        await LoadQueueAsync();
    }

    private void UpdateRolePresentation()
    {
        // Store workspace renders for every store-capable role; the customer panel renders
        // alongside it for the combined role.
        CustomerPanel.IsVisible = _profile.Role is AppUserRole.Customer or AppUserRole.Both;
    }

    private void UpdateDemoPresentation()
    {
        DemoBanner.IsVisible = _coordinator.IsDemo
            && _profile.Role is AppUserRole.Store or AppUserRole.Both;
    }

    private async void OnRetryClicked(object? sender, EventArgs e) => await LoadQueueAsync();

    private async void OnCustomerOtpClicked(object? sender, EventArgs e) =>
        await Navigation.PushModalAsync(new CustomerOtpPage());

    private async void OnCustomerInvoicesClicked(object? sender, EventArgs e) =>
        await Navigation.PushModalAsync(new CustomerInvoicesPage());

    private HubConnectionSettings? ResolveStoreSettings() => HubConnectionResolver.Resolve();

    private async Task LoadQueueAsync()
    {
        // PO 2026-12-01 §4: the workspace shows the pending-review queue — live data when a
        // session exists, otherwise clearly-marked demo data. Raw errors are recorded
        // diagnostically; the page shows a friendly retry state, never a stack dump.
        StatusLabel.IsVisible = false;
        EmptyState.IsVisible = false;
        EmptySubtitleLabel.IsVisible = true;
        RetryButton.IsVisible = false;
        _lastError = null;
        try
        {
            HubConnectionSettings? settings = _coordinator.Mode == ReviewDataMode.Real
                ? ResolveStoreSettings()
                : null;
            var rows = await _coordinator.LoadAsync(settings);
#if ANDROID
            AndroidStoreOfflineBanner.SetHubUnavailable(this, false);
#endif
            BindQueueItems(rows, LocalInvoiceHistory.HasHistory());
            StatusLabel.Text = FormattableString.Invariant($"{rows.Count} مورد در صف بازبینی است.");
            StatusLabel.IsVisible = rows.Count > 0;
        }
        catch (Exception exception) when (IsExpected(exception))
        {
#if ANDROID
            if (!_coordinator.IsDemo)
            {
                AndroidStoreOfflineBanner.SetHubUnavailable(this, true, LoadQueueAsync);
            }
#endif
            _lastError = StorePageDiagnostics.RecordPageError(nameof(MainPage), exception, ResolveStoreSettings());
            QueueItems.Children.Clear();
            // M-025 item 4: one shared sentence across the app; the technical detail is in the
            // copied report.
            EmptyTitleLabel.Text = HubServiceMessages.UnavailableTitle;
            EmptySubtitleLabel.Text = HubServiceMessages.UnavailableSubtitle;
            RetryButton.IsVisible = true;
            CreateFirstInvoiceButton.IsVisible = false;
            EmptyState.IsVisible = true;
        }
    }

    private void BindQueueItems(IReadOnlyList<ReviewQueueRow> rows, bool hasInvoiceHistory)
    {
        QueueItems.Children.Clear();

        if (rows.Count == 0)
        {
            if (string.IsNullOrEmpty(_lastError))
            {
                if (hasInvoiceHistory)
                {
                    // State C — invoices were received/issued before; nothing is waiting now.
                    // M-030 §4: the empty pending state is the logo + ONE short line, not a
                    // large empty area — the explanatory subtitle stays out of this state.
                    EmptyTitleLabel.Text = "هیچ فاکتور منتظری نیست";
                    EmptySubtitleLabel.IsVisible = false;
                    CreateFirstInvoiceButton.IsVisible = false;
                }
                else
                {
                    // State A — first-run store; no invoice exists yet.
                    EmptyTitleLabel.Text = "هنوز فاکتوری ثبت نشده است";
                    EmptySubtitleLabel.Text = "با دکمهٔ «ساخت فاکتور» اولین فاکتور را ثبت کنید. کندو فاکتورهایی را که از صحت آن‌ها مطمئن نیست، برای بازبینی شما نگه می‌دارد.";
                    CreateFirstInvoiceButton.IsVisible = true;
                    CreateFirstInvoiceButton.IsEnabled = ResolveStoreSettings() is not null;
                }

                RetryButton.IsVisible = false;
                EmptyState.IsVisible = true;
            }

            return;
        }

        EmptyState.IsVisible = false;
        EmptySubtitleLabel.IsVisible = true;
        CreateFirstInvoiceButton.IsVisible = false;
        foreach (var row in rows)
        {
            QueueItems.Add(BuildReviewCard(row));
        }
    }

    private View BuildReviewCard(ReviewQueueRow row)
    {
        bool isReview = string.Equals(row.QueueStatus, "REVIEW", StringComparison.Ordinal);

        var text = new VerticalStackLayout
        {
            Spacing = 6,
            VerticalOptions = LayoutOptions.Center,
            HorizontalOptions = LayoutOptions.Fill
        };
        text.Children.Add(new Label
        {
            Text = $"فاکتور {row.InvoiceNumber}",
            FontFamily = "Vazirmatn-Bold",
            FontSize = 16,
            TextColor = CardText
        });
        text.Children.Add(new Label
        {
            Text = row.CustomerPhoneDisplay,
            FontFamily = "Vazirmatn",
            FontSize = 14,
            TextColor = CardMuted
        });
        text.Children.Add(new Label
        {
            Text = $"تاریخ: {row.JalaliDate}",
            FontFamily = "Vazirmatn",
            FontSize = 13,
            TextColor = CardMuted
        });
        text.Children.Add(new Label
        {
            Text = row.AmountDisplay,
            FontFamily = "Vazirmatn-Bold",
            FontSize = 16,
            TextColor = AmountColor
        });

        var chip = new Border
        {
            BackgroundColor = isReview ? ReviewBadge : GreenBadge,
            StrokeThickness = 0,
            Padding = new Thickness(10, 4),
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 6 },
            HorizontalOptions = LayoutOptions.Start
        };
        chip.Content = new Label
        {
            Text = isReview ? "نیازمند بازبینی" : "پیامک ارسال شد",
            FontFamily = "Vazirmatn",
            FontSize = 14,
            TextColor = CreamColor
        };

        var actions = new HorizontalStackLayout
        {
            Spacing = 12,
            VerticalOptions = LayoutOptions.Center
        };
        if (isReview)
        {
            var approve = new Button
            {
                Text = "تأیید و ارسال پیامک",
                BackgroundColor = HoneyColor,
                TextColor = InkColor,
                FontFamily = "Vazirmatn-Bold",
                FontSize = 15,
                CornerRadius = 8,
                HeightRequest = 44,
                MinimumWidthRequest = 0,
                Padding = new Thickness(16, 0)
            };
            approve.Clicked += async (_, _) => await OpenReviewAsync(row);
            SemanticProperties.SetDescription(approve, "بازبینی و ارسال پیامک این فاکتور");
            actions.Children.Add(approve);

            var edit = new Button
            {
                Text = "ویرایش",
                BackgroundColor = WaxColor,
                TextColor = InkColor,
                FontFamily = "Vazirmatn",
                FontSize = 15,
                CornerRadius = 8,
                HeightRequest = 44,
                MinimumWidthRequest = 0,
                Padding = new Thickness(16, 0)
            };
            edit.Clicked += async (_, _) => await OpenReviewAsync(row);
            SemanticProperties.SetDescription(edit, "ویرایش اطلاعات این فاکتور");
            actions.Children.Add(edit);
        }
        else
        {
            var resend = new Button
            {
                Text = "ارسال دوباره",
                BackgroundColor = WaxColor,
                TextColor = InkColor,
                FontFamily = "Vazirmatn",
                FontSize = 15,
                CornerRadius = 8,
                HeightRequest = 44,
                MinimumWidthRequest = 0,
                Padding = new Thickness(16, 0)
            };
            resend.Clicked += async (_, _) => await OpenReviewAsync(row);
            SemanticProperties.SetDescription(resend, "ارسال دوباره پیامک فاکتور");
            actions.Children.Add(resend);
        }

        var statusColumn = new VerticalStackLayout
        {
            Spacing = 8,
            VerticalOptions = LayoutOptions.Center,
            HorizontalOptions = LayoutOptions.End
        };
        statusColumn.Children.Add(chip);
        if (isReview && row.ReasonDisplay.Length > 0)
        {
            statusColumn.Children.Add(new Label
            {
                Text = row.ReasonDisplay,
                FontFamily = "Vazirmatn",
                FontSize = 14,
                TextColor = CardText
            });
        }

        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitionCollection
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto)
            },
            ColumnSpacing = 24
        };
        Grid.SetColumn(text, 0);
        Grid.SetColumn(statusColumn, 1);
        grid.Children.Add(text);
        grid.Children.Add(statusColumn);

        var stack = new VerticalStackLayout
        {
            Spacing = 12
        };
        stack.Children.Add(grid);
        stack.Children.Add(new BoxView { HeightRequest = 1, Color = CardDivider });
        stack.Children.Add(actions);

        var card = new Border
        {
            BackgroundColor = CardBackground,
            StrokeThickness = 0,
            Padding = new Thickness(20),
            Content = stack
        };
        StoreSidebarHelper.ApplyRoundedCorners(card, 12);
        return card;
    }

    private async Task OpenReviewAsync(ReviewQueueRow row)
    {
        try
        {
            var settings = ResolveStoreSettings();
            await PushStorePageAsync(new ReviewQueuePage(_coordinator, settings, row.ReviewId));
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _lastError = StorePageDiagnostics.RecordPageError(nameof(MainPage), exception, ResolveStoreSettings());
            StatusLabel.Text = "باز کردن صفحهٔ بازبینی ناموفق بود.";
            StatusLabel.IsVisible = true;
        }
    }

    // ---------- Android-only pairing (Windows pairs in first-run Setup/Devices) ----------

    private async void OnPairClicked(object? sender, EventArgs e)
    {
        PairButton.IsEnabled = false;
        PairingStatusLabel.Text = "در حال اتصال به سرویس کندو…";
        try
        {
            var code = PairingCodeParser.Parse(PairingCodeEntry.Text);
            var result = await new HubPairingDataSource(_httpClient).PairAsync(
                code, PairingLabelEntry.Text);
            PairingCodeEntry.Text = string.Empty;
            _coordinator.UseReal();
            // Persist the device/session token to the shared token file so all
            // pages can access it without re-entering credentials.
            try
            {
                _tokenFile.Save(new DeviceTokenRecord(result.SessionToken, result.StoreId));
                HubConnectionResolver.SaveHubBaseUrl(result.HubEndpoint);
                ReviewModeStore.Save(real: true);
            }
            catch (Exception)
            {
                // Pairing succeeded. Persisting credentials and endpoint is best-effort;
                // the current page still has the live session available via files written below.
            }

            UpdateDemoPresentation();
            UpdateActionButtonState();
            PairingStatusLabel.Text = $"به فروشگاه متصل شد؛ سطح {result.OperatorLevel ?? "ثبت نشده"}.";
            await LoadQueueAsync();
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            PairingStatusLabel.Text = exception.Message;
        }
        finally
        {
            PairButton.IsEnabled = true;
        }
    }

    // ---------- Quick actions (compact; also reachable via the rail) ----------

    private async void OnCreateInvoiceClicked(object? sender, EventArgs e)
    {
        try
        {
            var settings = ResolveStoreSettings();
            if (settings is null)
            {
                StatusLabel.Text = "ابتدا اتصال فروشگاه را انجام دهید.";
                StatusLabel.IsVisible = true;
                return;
            }

            await PushStorePageAsync(new CreateInvoicePage(settings));
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            StatusLabel.Text = exception.Message;
            StatusLabel.IsVisible = true;
        }
    }

    private async void OnProductEditorClicked(object? sender, EventArgs e)
    {
        try
        {
            var settings = ResolveStoreSettings();
            if (settings is null)
            {
                StatusLabel.Text = "ابتدا اتصال فروشگاه را انجام دهید.";
                StatusLabel.IsVisible = true;
                return;
            }

            await PushStorePageAsync(new ProductEditorPage(settings));
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            StatusLabel.Text = exception.Message;
            StatusLabel.IsVisible = true;
        }
    }

    private async void OnCustomersClicked(object? sender, EventArgs e)
    {
        try
        {
            var settings = ResolveStoreSettings();
            if (settings is null)
            {
                StatusLabel.Text = "ابتدا اتصال فروشگاه را انجام دهید.";
                StatusLabel.IsVisible = true;
                return;
            }

            await PushStorePageAsync(new CustomersPage(settings));
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            StatusLabel.Text = exception.Message;
            StatusLabel.IsVisible = true;
        }
    }

    private async void OnReturnsClicked(object? sender, EventArgs e)
    {
        try
        {
            var settings = ResolveStoreSettings();
            await PushStorePageAsync(new ReturnsPage(settings));
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            StatusLabel.Text = exception.Message;
            StatusLabel.IsVisible = true;
        }
    }

    private async void OnInvoicesClicked(object? sender, EventArgs e)
    {
        try
        {
            var settings = ResolveStoreSettings();
            await PushStorePageAsync(new InvoicesListPage(settings));
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            StatusLabel.Text = exception.Message;
            StatusLabel.IsVisible = true;
        }
    }

    private async Task PushStorePageAsync(ContentPage page)
    {
#if ANDROID
        AndroidStoreOfflineBanner.Attach(page);
#endif
        await Navigation.PushAsync(page);
    }

    private void UpdateActionButtonState()
    {
        var hasSettings = ResolveStoreSettings() is not null;
        CreateInvoiceButton.IsEnabled = hasSettings;
        ProductEditorButton.IsEnabled = hasSettings;
        CustomersButton.IsEnabled = hasSettings;
        ReturnsButton.IsEnabled = hasSettings;
        InvoicesButton.IsEnabled = hasSettings;
    }

    private static bool IsExpected(Exception exception) => exception is ArgumentException or
        FormatException or HttpRequestException or JsonException or InvalidOperationException or
        TaskCanceledException or CryptographicException;
}
