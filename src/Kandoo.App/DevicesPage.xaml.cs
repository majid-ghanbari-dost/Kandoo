using System.Security.Cryptography;
using System.Text.Json;

using Kandoo.App.Logic;

namespace Kandoo.App;

public sealed partial class DevicesPage : ContentPage
{
    private readonly HttpClient _httpClient = StoreSidebarHelper.CreateHubHttpClient();
    private HubConnectionSettings? _settings;
    private IReadOnlyList<DeviceRow> _devices = Array.Empty<DeviceRow>();
    private IReadOnlyList<DeviceHistoryRow> _deviceHistory = Array.Empty<DeviceHistoryRow>();
    private IssuedPairingGrant? _latestGrant;
    private string? _lastError;

    public DevicesPage(HubConnectionSettings? settings = null)
    {
        _settings = HubConnectionResolver.Resolve(settings) ?? settings;
        InitializeComponent();
        StoreSidebarHelper.AttachSidebar(
            this,
            SidebarHost,
            StoreSidebarSection.Devices,
            () => _settings);

        StoreSidebarHelper.ApplyRoundedCorners(GuideCard, 12);
        StoreSidebarHelper.ApplyRoundedCorners(AddPhoneCard, 12);
        StoreSidebarHelper.ApplyRoundedCorners(ConnectedDevicesCard, 12);
        StoreSidebarHelper.ApplyRoundedCorners(DeviceHistoryCard, 12);
        StoreSidebarHelper.ApplyRoundedCorners(EmptyState, 12);
        StoreSidebarHelper.ApplyRoundedCorners(RolePickerBorder, 8);
        StoreSidebarHelper.ApplyRoundedCorners(LanEndpointBorder, 8);
        StoreSidebarHelper.ApplyRoundedCorners(PairingCodeBox, 8);

        RolePicker.SelectedIndex = 0;
        LanEndpointEntry.Text = HubDeviceAdministrationDataSource.SuggestCompanionHttpsEndpoint(_settings?.BaseUrl);

        RenderDeviceRows();
        StatusLabel.Text = HasValidSettings(_settings)
            ? "آماده بارگذاری دستگاه‌های متصل."
            : "تنظیمات نشست مالک سرویس کندو یافت نشد؛ ابتدا راه‌اندازی فروشگاه را انجام دهید.";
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
        if (string.IsNullOrWhiteSpace(LanEndpointEntry.Text))
        {
            LanEndpointEntry.Text = HubDeviceAdministrationDataSource.SuggestCompanionHttpsEndpoint(_settings?.BaseUrl);
        }

        if (HasValidSettings(_settings))
        {
            await LoadDevicesFromHubAsync();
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
    /// PO-01: the device rows are built in code with the colours of the theme active when they were
    /// built; after a Moon/Sun switch they kept the old theme's text colour on the new surface.
    /// They are rebuilt on every theme change.
    /// </summary>
    private void OnThemeChanged(object? sender, AppThemeChangedEventArgs e) =>
        Dispatcher.Dispatch(() =>
        {
            RenderDeviceRows();
            RenderDeviceHistory();
        });

    private async void OnRefreshDevicesClicked(object? sender, EventArgs e)
    {
        await LoadDevicesFromHubAsync();
    }

    private async Task LoadDevicesFromHubAsync()
    {
        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        if (!HasValidSettings(_settings))
        {
            StatusLabel.TextColor = StoreSidebarHelper.StatusReview;
            StatusLabel.Text = "نشست مالک سرویس کندو برای مدیریت دستگاه‌ها لازم است.";
            UpdateEmptyState(isEmpty: true, errorMessage: "تنظیمات نشست مالک سرویس کندو یافت نشد.", isHubOffline: false);
            return;
        }

        RefreshDevicesButton.IsEnabled = false;
        _lastError = null;
        try
        {
            var source = new HubDeviceAdministrationDataSource(_httpClient, _settings!);
            _devices = await source.ListAsync();
            RenderDeviceRows();
            var activeAccess = _devices.Count(device => device.PairingStatus == "ACTIVE");
            var revokedAccess = _devices.Count - activeAccess;
            StatusLabel.TextColor = StoreSidebarHelper.StatusGreen;
            StatusLabel.Text = FormattableString.Invariant(
                $"{_devices.Count} دستگاه ثبت‌شده؛ دسترسی {activeAccess} دستگاه برقرار و {revokedAccess} دستگاه لغو شده است.");
            await LoadDeviceHistoryAsync(source);
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _lastError = StorePageDiagnostics.RecordPageError(nameof(DevicesPage), exception, _settings);
            _devices = Array.Empty<DeviceRow>();
            DeviceItems.Children.Clear();
            var isOffline = exception is HttpRequestException or TaskCanceledException;
            StatusLabel.TextColor = StoreSidebarHelper.StatusReview;
            StatusLabel.Text = isOffline ? HubServiceMessages.UnavailableTitle : $"خطا در دریافت دستگاه‌ها.";
            UpdateEmptyState(isEmpty: true, errorMessage: exception.Message, isHubOffline: isOffline);
        }
        finally
        {
            RefreshDevicesButton.IsEnabled = true;
        }
    }

    private async Task LoadDeviceHistoryAsync(HubDeviceAdministrationDataSource source)
    {
        try
        {
            _deviceHistory = await source.ListHistoryAsync();
            RenderDeviceHistory();
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _deviceHistory = Array.Empty<DeviceHistoryRow>();
            DeviceHistoryItems.Children.Clear();
            DeviceHistoryStatusLabel.Text = "دریافت سابقه اتصال ناموفق بود؛ فهرست دستگاه‌ها همچنان به‌روز است.";
        }
    }

    private void RenderDeviceHistory()
    {
        DeviceHistoryItems.Children.Clear();
        if (_deviceHistory.Count == 0)
        {
            DeviceHistoryStatusLabel.Text = "هنوز رویدادی در سابقه دستگاه‌ها ثبت نشده است.";
            return;
        }

        DeviceHistoryStatusLabel.Text = $"{_deviceHistory.Count} رویداد اخیر";
        foreach (var entry in _deviceHistory)
        {
            var name = entry.OperatorName ?? entry.Label ?? entry.DeviceId.ToString("N")[..8];
            var mobile = string.IsNullOrWhiteSpace(entry.OperatorMobile) ? string.Empty : $" · {entry.OperatorMobile}";
            var eventLabel = entry.EventType switch
            {
                "DEVICE_PAIRED" => "گوشی جفت‌سازی و ثبت شد",
                "DEVICE_SESSION_RESUMED" => "نشست دستگاه دوباره برقرار شد",
                "DEVICE_DISCONNECTED" => "قفل‌های کاری دستگاه آزاد شد",
                "DEVICE_REVOKED" => "دسترسی دستگاه لغو شد",
                "DEVICE_LEVEL_CHANGED" => "سطح دسترسی تغییر کرد",
                _ => "رویداد دستگاه"
            };
            DeviceHistoryItems.Add(new Label
            {
                Text = $"{HubStatusRow.FormatPersianTimestamp(entry.OccurredAt)} — {name}{mobile}\n{eventLabel}",
                FontFamily = "Vazirmatn",
                FontSize = 13,
                TextColor = StoreSidebarHelper.SecondaryText
            });
        }
    }

    private async void OnGeneratePairingCodeClicked(object? sender, EventArgs e)
    {
        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        if (!HasValidSettings(_settings))
        {
            StatusLabel.TextColor = StoreSidebarHelper.StatusReview;
            StatusLabel.Text = "برای ساخت کد جفت‌سازی واقعی، نشست فعال مالک روی سرویس کندو لازم است.";
            return;
        }

        GeneratePairingCodeButton.IsEnabled = false;
        try
        {
            var source = new HubDeviceAdministrationDataSource(_httpClient, _settings!);
            if (_devices.Count == 0)
            {
                _devices = await source.ListAsync();
                RenderDeviceRows();
            }

            var activeHub = _devices.FirstOrDefault(d => d.DeviceRole == "HUB" && !d.IsRevoked);
            if (activeHub is null)
            {
                StatusLabel.TextColor = StoreSidebarHelper.StatusReview;
                StatusLabel.Text = "دستگاه خود سرویس کندو در فهرست دستگاه‌های فروشگاه یافت نشد.";
                return;
            }

            // PM 2026-12-26 (phone pairing): the phone can only reach the Hub when the Hub listens on the
            // store network. That is OFF until the owner first issues a pairing code; enabling it restarts
            // the Hub once, before the grant is created.
            if (HubLanAccess.Enable())
            {
                StatusLabel.TextColor = StoreSidebarHelper.SecondaryText;
                StatusLabel.Text = "در حال آماده‌سازی اتصال گوشی؛ چند لحظه صبر کنید…";
                await Task.Run(() => HubSupervisor.Shared.EnsureStartedWithCurrentProof(
                    HubConnectionResolver.LoadHubBaseUrl()));
            }

            var requestedLevel = DeviceLevels.FromOptionIndex(RolePicker.SelectedIndex);
            var grant = await source.IssuePairingGrantAsync(
                activeHub.DeviceId,
                LanEndpointEntry.Text ?? string.Empty,
                requestedLevel,
                operatorName: OperatorName,
                operatorMobile: OperatorMobile);

            _latestGrant = grant;
            PairingCodeLabel.Text = grant.DisplayCode;
            PairingExpiryNoteLabel.Text =
                $"معتبر تا {HubStatusRow.FormatPersianTimestamp(grant.ExpiresAt)} (یک‌بارمصرف · فقط برای مدت کوتاه معتبر است)";
            CopyPairingJsonButton.IsVisible = true;
            CopyPairingJsonButton.Text = "کپی بسته جفت‌سازی";

            StatusLabel.TextColor = StoreSidebarHelper.StatusGreen;
            StatusLabel.Text = $"کد جفت‌سازی یک‌بارمصرف با سطح «{DeviceLevels.ToPersianOptionLabel(grant.OperatorLevel)}» صادر شد.";
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _lastError = StorePageDiagnostics.RecordPageError(nameof(DevicesPage), exception, _settings);
            StatusLabel.TextColor = StoreSidebarHelper.StatusReview;
            StatusLabel.Text = $"صدور کد جفت‌سازی ناموفق بود.";
        }
        finally
        {
            GeneratePairingCodeButton.IsEnabled = true;
        }
    }

    private async void OnCopyPairingJsonClicked(object? sender, EventArgs e)
    {
        if (_latestGrant is null)
        {
            return;
        }

        try
        {
            await Clipboard.Default.SetTextAsync(_latestGrant.RawQrJson);
            CopyPairingJsonButton.Text = "کپی شد ✓";
        }
        catch (Exception exception)
        {
            StatusLabel.TextColor = StoreSidebarHelper.StatusReview;
            _lastError = StorePageDiagnostics.RecordPageError(nameof(DevicesPage), exception, _settings);
            StatusLabel.Text = $"کپی بسته جفت‌سازی ناموفق بود.";
        }
    }

    private void RenderDeviceRows()
    {
        DeviceItems.Children.Clear();
        if (_devices.Count == 0)
        {
            UpdateEmptyState(isEmpty: true, errorMessage: null);
            return;
        }

        foreach (var device in _devices)
        {
            DeviceItems.Add(BuildDeviceRowView(device));
        }

        UpdateEmptyState(isEmpty: false, errorMessage: null);
    }

    private void UpdateEmptyState(bool isEmpty, string? errorMessage, bool isHubOffline = false)
    {
        EmptyState.IsVisible = isEmpty;
        var hasError = !string.IsNullOrWhiteSpace(errorMessage);
        EmptyState.Stroke = hasError
            ? StoreSidebarHelper.Review
            : (KandooTheme.Current() == AppTheme.Dark
                ? Color.FromArgb("#3D3225")
                : StoreSidebarHelper.DividerCream);
        EmptyState.StrokeThickness = hasError ? 2 : 1;
        RetryDevicesButton.IsVisible = hasError;
        CopyReportButton.IsVisible = hasError;
        CopyReportButton.Text = "کپی گزارش خطا";
        EmptyTitleLabel.Text = hasError
            ? (isHubOffline ? HubServiceMessages.UnavailableTitle : HubServiceMessages.UnexpectedTitle)
            : "هنوز دستگاه متصلی دریافت نشده است";
        // PO defect round (empty state unreadable in one theme): the title color is owned by
        // the XAML AppThemeBinding (Light=Ink / Dark=DarkText) on EmptyTitleLabel — same fix
        // as the Products/Customers empty states. An imperative assignment here painted a
        // fixed color that went STALE after a runtime Moon/Sun toggle (dark ink on the dark
        // card) and kept the binding from updating. The error accent stays with the Review
        // stroke plus the Review/DarkReview EmptyErrorLabel.
        EmptySubtitleLabel.Text = hasError
            ? (isHubOffline
                ? HubServiceMessages.UnavailableSubtitle
                : HubServiceMessages.UnexpectedSubtitle)
            : "با صدور کد جفت‌سازی در بالا، گوشی فروشنده یا اپراتور را متصل کنید.";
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

    /// <summary>PO-12: the store never sees the technical platform word «HUB».</summary>
    private static string FriendlyPlatform(string platform) =>
        platform.Trim().ToUpperInvariant() switch
        {
            "ANDROID" => "اندروید",
            "WINDOWS" => "ویندوز",
            "IOS" => "آیفون",
            _ => platform
        };

    private View BuildDeviceRowView(DeviceRow device)
    {
        var container = new VerticalStackLayout { Spacing = 8 };
        container.Add(new BoxView { HeightRequest = 1, Color = StoreSidebarHelper.DividerCream });

        var rowGrid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Auto)
            },
            ColumnSpacing = 10,
            Padding = new Thickness(0, 6)
        };

        // PO-12 (screens 8, 11, 44): «Store Hub» and «پلتفرم: HUB» are technical words; the
        // store's own computer is shown as such.
        var isHub = string.Equals(device.DeviceRole, "HUB", StringComparison.OrdinalIgnoreCase);
        var displayName = isHub
            ? "کامپیوتر اصلی فروشگاه"
            : device.OperatorName ?? device.Label;

        var infoStack = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center };
        var statusTag = isHub ? string.Empty : device.IsRevoked ? " · دسترسی لغو شده" : " · دسترسی فعال";
        // PO-01 (screen 44): the name was the FIXED dark Ink — invisible on the dark card.
        // The theme-aware text colour is used instead (rows are rebuilt on a theme change).
        infoStack.Add(new Label
        {
            Text = displayName,
            FontFamily = "Vazirmatn-Bold",
            FontSize = 16,
            TextColor = device.IsRevoked ? StoreSidebarHelper.SecondaryText : StoreSidebarHelper.FieldText
        });
        infoStack.Add(new Label
        {
            Text = isHub
                ? $"سطح: {device.PersianLevelDisplay}"
                : $"سطح: {device.PersianLevelDisplay} · پلتفرم: {FriendlyPlatform(device.Platform)}{statusTag}",
            FontFamily = "Vazirmatn",
            FontSize = 14,
            TextColor = StoreSidebarHelper.SecondaryText
        });
        if (!isHub && !string.IsNullOrWhiteSpace(device.OperatorMobile))
        {
            infoStack.Add(new Label
            {
                Text = $"شماره همراه: {device.OperatorMobile}",
                FontFamily = "Vazirmatn",
                FontSize = 13,
                TextColor = StoreSidebarHelper.SecondaryText
            });
        }
        rowGrid.Add(infoStack, 0, 0);

        if (device.CanAdminister)
        {
            var changeLevelBtn = new Button
            {
                Text = "تغییر سطح",
                FontFamily = "Vazirmatn-Bold",
                FontSize = 14,
                BackgroundColor = StoreSidebarHelper.WaxSurface,
                TextColor = StoreSidebarHelper.FieldText,
                CornerRadius = 8,
                MinimumHeightRequest = 44,
                Padding = new Thickness(16, 0)
            };
            changeLevelBtn.Clicked += async (_, _) => await PromptChangeLevelAsync(device);
            rowGrid.Add(changeLevelBtn, 1, 0);

            var revokeBtn = new Button
            {
                Text = "قطع دسترسی",
                FontFamily = "Vazirmatn-Bold",
                FontSize = 14,
                BackgroundColor = StoreSidebarHelper.Review,
                TextColor = Colors.White,
                CornerRadius = 8,
                MinimumHeightRequest = 44,
                Padding = new Thickness(16, 0)
            };
            revokeBtn.Clicked += async (_, _) => await ConfirmAndRevokeAsync(device);
            rowGrid.Add(revokeBtn, 2, 0);
        }

        container.Add(rowGrid);
        return container;
    }

    private async Task PromptChangeLevelAsync(DeviceRow device)
    {
        var sellerOpt = DeviceLevels.ToPersianOptionLabel(DeviceLevels.Seller);
        var operatorOpt = DeviceLevels.ToPersianOptionLabel(DeviceLevels.Operator);
        var managerOpt = DeviceLevels.ToPersianOptionLabel(DeviceLevels.Manager);

        var picked = await DisplayActionSheet(
            $"تغییر سطح دسترسی «{device.Label}»",
            "انصراف",
            null,
            sellerOpt,
            operatorOpt,
            managerOpt);

        var nextLevel = picked == sellerOpt
            ? DeviceLevels.Seller
            : picked == operatorOpt
                ? DeviceLevels.Operator
                : picked == managerOpt
                    ? DeviceLevels.Manager
                    : null;

        if (nextLevel is null || _settings is null)
        {
            return;
        }

        try
        {
            var source = new HubDeviceAdministrationDataSource(_httpClient, _settings);
            await source.ChangeLevelAsync(device.DeviceId, nextLevel);
            await LoadDevicesFromHubAsync();
            StatusLabel.TextColor = StoreSidebarHelper.StatusGreen;
            StatusLabel.Text = $"سطح دسترسی «{device.Label}» به «{DeviceLevels.ToPersianOptionLabel(nextLevel)}» تغییر یافت.";
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _lastError = StorePageDiagnostics.RecordPageError(nameof(DevicesPage), exception, _settings);
            StatusLabel.TextColor = StoreSidebarHelper.StatusReview;
            StatusLabel.Text = $"تغییر سطح دسترسی ناموفق بود.";
        }
    }

    private async Task ConfirmAndRevokeAsync(DeviceRow device)
    {
        var confirmed = await KandooDialog.ShowAsync(
            this,
            "قطع دسترسی دستگاه",
            $"آیا مطمئن هستید که دسترسی دستگاه «{device.Label}» فوراً قطع شود؟ نشست‌های فعال این گوشی بلافاصله باطل می‌شوند.",
            "بله، قطع دسترسی",
            "انصراف");
        if (!confirmed || _settings is null)
        {
            return;
        }

        try
        {
            var source = new HubDeviceAdministrationDataSource(_httpClient, _settings);
            await source.RevokeAsync(device.DeviceId);
            await LoadDevicesFromHubAsync();
            StatusLabel.TextColor = StoreSidebarHelper.StatusGreen;
            StatusLabel.Text = $"دسترسی دستگاه «{device.Label}» قطع شد.";
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _lastError = StorePageDiagnostics.RecordPageError(nameof(DevicesPage), exception, _settings);
            StatusLabel.TextColor = StoreSidebarHelper.StatusReview;
            StatusLabel.Text = $"قطع دسترسی ناموفق بود.";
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
