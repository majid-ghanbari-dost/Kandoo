using System.Security.Cryptography;
using System.Text.Json;
using Kandoo.Core;

namespace Kandoo.App;

public partial class SettingsPage : ContentPage
{
    private readonly HttpClient _httpClient = StoreSidebarHelper.CreateHubHttpClient();
    private readonly StoreLocalSettingsStore _localSettingsStore =
        new(appDataDirectory: null, defaultDataRoot: TryReadRegistryDataDirectory());
    private HubConnectionSettings? _settings;
    private string? _lastError;

    public SettingsPage(HubConnectionSettings? settings = null)
    {
        _settings = HubConnectionResolver.Resolve(settings) ?? settings;
        InitializeComponent();
        StoreSidebarHelper.AttachSidebar(
            this,
            SidebarHost,
            StoreSidebarSection.Settings,
            () => _settings);

        ApplyRoundedChrome();
        LoadLocalSettings();
        RefreshLocalOutboxSummary();
        RefreshCaptureManifestSummary();

        StatusLabel.Text = HasValidSettings(_settings)
            ? "آماده بررسی وضعیت هاب."
            : "تنظیمات اتصال به هاب یافت نشد؛ ابتدا راه‌اندازی یا جفت‌سازی را انجام دهید.";
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        StoreIdValueEntry.Text = _settings is not null && _settings.StoreId != Guid.Empty
            ? _settings.StoreId.ToString("D")
            : "ثبت نشده";
        RefreshCaptureManifestSummary();
        AppVersionStatusLabel.Text = $"نسخه فعلی: {CurrentAppVersion()}";

        if (HasValidSettings(_settings))
        {
            await RefreshStatusFromHubAsync();
        }
    }

    private void ApplyRoundedChrome()
    {
        Border[] cards =
        {
            ErrorStateCard, HubStatusCard, StoreProfileCard, SmsCard, BackupCard, PrinterCaptureCard
        };
        foreach (var card in cards)
        {
            StoreSidebarHelper.ApplyRoundedCorners(card, 12);
        }

        Border[] inputs =
        {
            RestoreButtonBorder, StoreNameBorder, ManagerNameBorder, ManagerPhoneBorder,
            StoreIdBorder, SmsApiKeyBorder, SmsSenderLineBorder, SmsTestPhoneBorder,
            BackupPathBorder, PrinterNameBorder, SpoolDirBorder, CaptureDirBorder
        };
        foreach (var border in inputs)
        {
            StoreSidebarHelper.ApplyRoundedCorners(border, 8);
        }

        StoreSidebarHelper.ApplyRoundedCorners(SyncChipBadge, 6);
    }

    private void LoadLocalSettings()
    {
        var record = _localSettingsStore.Load();
        StoreNameEntry.Text = record.StoreName;
        ManagerNameEntry.Text = record.ManagerName;
        ManagerPhoneEntry.Text = record.ManagerPhone;
        StoreIdValueEntry.Text = _settings is not null && _settings.StoreId != Guid.Empty
            ? _settings.StoreId.ToString("D")
            : "ثبت نشده";
        LogsDirectoryValueLabel.Text = Path.Combine(_localSettingsStore.DefaultDataRoot, "logs");

        SmsEnabledCheckBox.IsChecked = record.SmsEnabled;
        SmsSenderLineEntry.Text = record.SmsSenderLine;
        SmsTestPhoneEntry.Text = record.SmsTestPhone;

        BackupPathEntry.Text = record.BackupDirectory;
        BackupScheduleValueLabel.Text = record.BackupSchedule;

        DefaultPrintCheckBox.IsChecked = record.DefaultPrintCustomerInvoice;
        PrinterNameEntry.Text = record.PrinterName;
        CaptureEnabledCheckBox.IsChecked = record.CaptureEnabled;
        SpoolDirectoryEntry.Text = record.SpoolDirectory;
        CaptureDirectoryEntry.Text = record.CaptureDirectory;
    }

    private StoreLocalSettingsRecord BuildCurrentRecord() => new(
        StoreName: StoreNameEntry.Text ?? string.Empty,
        ManagerName: ManagerNameEntry.Text ?? string.Empty,
        ManagerPhone: ManagerPhoneEntry.Text ?? string.Empty,
        SmsEnabled: SmsEnabledCheckBox.IsChecked,
        SmsSenderLine: SmsSenderLineEntry.Text ?? string.Empty,
        SmsTestPhone: SmsTestPhoneEntry.Text ?? string.Empty,
        BackupDirectory: BackupPathEntry.Text ?? string.Empty,
        BackupSchedule: BackupScheduleValueLabel.Text ?? "هر شب ساعت ۲۳:۰۰ + پشتیبان دوره‌ای هاب",
        DefaultPrintCustomerInvoice: DefaultPrintCheckBox.IsChecked,
        PrinterName: PrinterNameEntry.Text ?? string.Empty,
        CaptureEnabled: CaptureEnabledCheckBox.IsChecked,
        SpoolDirectory: SpoolDirectoryEntry.Text ?? string.Empty,
        CaptureDirectory: CaptureDirectoryEntry.Text ?? string.Empty);

    private async void OnRefreshStatusClicked(object? sender, EventArgs e)
    {
        await RefreshStatusFromHubAsync();
    }

    private async Task RefreshStatusFromHubAsync()
    {
        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        if (!HasValidSettings(_settings))
        {
            StatusLabel.TextColor = StoreThemeColors.ReviewInlineText;
            StatusLabel.Text = "تنظیمات اتصال به هاب و نشست دستگاه لازم است.";
            return;
        }

        RefreshStatusButton.IsEnabled = false;
        _lastError = null;
        ErrorStateCard.IsVisible = false;
        try
        {
            var statusSource = new HubStatusDataSource(_httpClient, _settings!);
            var status = await statusSource.GetStatusAsync();
            var stats = await statusSource.GetStatsAsync();
            HubReplicationStatusRow? replication = null;
            try
            {
                replication = await statusSource.TryGetReplicationAsync();
            }
            catch (Exception ex) when (IsExpected(ex))
            {
                replication = null;
            }

            HubVersionValueLabel.Text = status.VersionDisplay;
            HubLastSyncValueLabel.Text = status.LastSyncDisplay;
            HubLastBackupValueLabel.Text = status.LastBackupDisplay;
            HubFreeDiskValueLabel.Text = status.FreeDiskDisplay;
            HubSmsStateValueLabel.Text = status.SmsDisplay;
            if (status.SmsEnabled is bool smsEn)
            {
                SmsEnabledCheckBox.IsChecked = smsEn;
            }

            if (replication is not null)
            {
                SyncChipLabel.Text = replication.ChipBadgeText;
                SyncChipBadge.BackgroundColor = Color.FromArgb(replication.ChipBadgeHex);
                SyncDetailValueLabel.Text = replication.QueueDetailDisplay;
            }
            else
            {
                SyncChipLabel.Text = "در دسترس نیست";
                SyncChipBadge.BackgroundColor = StoreThemeColors.MutedFill;
                SyncDetailValueLabel.Text = "نقطهٔ وضعیت صف همگام‌سازی در این نسخه از هاب فعال نیست.";
            }

            StatusLabel.TextColor = StoreThemeColors.GreenInlineText;
            StatusLabel.Text = FormattableString.Invariant(
                $"وضعیت هاب بارگذاری شد · امروز: {stats.InvoiceCount:N0} فاکتور ({stats.SalesDisplay}).");
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _lastError = StorePageDiagnostics.RecordPageError(nameof(SettingsPage), exception, _settings);
            var isOffline = exception is HttpRequestException or TaskCanceledException;
            StatusLabel.TextColor = StoreThemeColors.ReviewInlineText;
            StatusLabel.Text = isOffline ? "ارتباط با هاب قطع است." : "خطا در بررسی وضعیت هاب.";
            ErrorTitleLabel.Text = isOffline ? "ارتباط با هاب قطع است" : "خطای غیرمنتظره";
            ErrorDetailLabel.Text = exception.Message;
            CopyStatusLabel.Text = string.Empty;
            ErrorStateCard.IsVisible = true;
        }
        finally
        {
            RefreshStatusButton.IsEnabled = true;
        }
    }

    private void OnSaveStoreProfileClicked(object? sender, EventArgs e)
    {
        try
        {
            var saved = _localSettingsStore.Save(BuildCurrentRecord());
            StoreNameEntry.Text = saved.StoreName;
            ManagerNameEntry.Text = saved.ManagerName;
            ManagerPhoneEntry.Text = saved.ManagerPhone;
            StoreProfileStatusLabel.TextColor = StoreThemeColors.GreenInlineText;
            StoreProfileStatusLabel.Text = "مشخصات فروشگاه و مدیر در تنظیمات محلی ذخیره شد.";
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            StoreProfileStatusLabel.TextColor = StoreThemeColors.ReviewInlineText;
            StoreProfileStatusLabel.Text = $"ذخیرهٔ مشخصات فروشگاه ناموفق بود: {exception.Message}";
        }
    }

    private async void OnOpenDevicesClicked(object? sender, EventArgs e)
    {
        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        await Navigation.PushAsync(new DevicesPage(_settings));
    }

    private void OnSaveSmsClicked(object? sender, EventArgs e)
    {
        // Security rule from Settings.dc.html: never persist or echo raw API keys in UI or local settings JSON.
        var hadKeyInput = !string.IsNullOrWhiteSpace(SmsApiKeyEntry.Text);
        SmsApiKeyEntry.Text = string.Empty;

        try
        {
            var saved = _localSettingsStore.Save(BuildCurrentRecord());
            SmsSenderLineEntry.Text = saved.SmsSenderLine;
            SmsTestPhoneEntry.Text = saved.SmsTestPhone;
            OutboxValueLabel.TextColor = StoreThemeColors.GreenInlineText;
            OutboxValueLabel.Text = hadKeyInput
                ? "خط فرستنده ذخیره شد. کلید دسترسی در رابط کاربری ذخیره یا بازنمایش نمی‌شود؛ کلید درگاه فقط در تنظیمات امن میزبان هاب نگه‌داری می‌شود."
                : "تنظیمات پیامک در این دستگاه ذخیره شد.";
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            OutboxValueLabel.TextColor = StoreThemeColors.ReviewInlineText;
            OutboxValueLabel.Text = $"ذخیرهٔ تنظیمات پیامک ناموفق بود: {exception.Message}";
        }
    }

    private void OnSendTestSmsClicked(object? sender, EventArgs e)
    {
        var phone = HubConnectionResolver.NormalizeAsciiDigits(SmsTestPhoneEntry.Text);
        if (string.IsNullOrWhiteSpace(phone))
        {
            phone = HubConnectionResolver.NormalizeAsciiDigits(ManagerPhoneEntry.Text);
        }

        if (string.IsNullOrWhiteSpace(phone))
        {
            OutboxValueLabel.TextColor = StoreThemeColors.ReviewInlineText;
            OutboxValueLabel.Text = "شمارهٔ موبایل را در فیلد «شماره‌ی من برای ارسال آزمایشی» یا «موبایل مدیر» وارد کنید.";
            return;
        }

        try
        {
            var outboxDir = GetLocalOutboxDirectory();
            var provider = new DemoSmsProvider(outboxDir);
            provider.Send(phone, "پیامک آزمایشی کندو — اتصال محلی پیامک بررسی شد.");
            RefreshLocalOutboxSummary(
                prefix: $"پیامک آزمایشی برای {phone} در outbox محلی ثبت شد (ارسال شبکه‌ای در دمو غیرفعال است).");
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            OutboxValueLabel.TextColor = StoreThemeColors.ReviewInlineText;
            OutboxValueLabel.Text = $"ثبت پیامک آزمایشی ناموفق بود: {exception.Message}";
        }
    }

    private void RefreshLocalOutboxSummary(string? prefix = null)
    {
        var outboxFile = Path.Combine(GetLocalOutboxDirectory(), "demo-sms.log");
        var count = File.Exists(outboxFile) ? File.ReadAllLines(outboxFile).Length : 0;
        var summary = FormattableString.Invariant($"تعداد پیامک‌های ثبت‌شده در outbox محلی: {count:N0}");
        OutboxValueLabel.TextColor = StoreThemeColors.MutedDeepText;
        OutboxValueLabel.Text = string.IsNullOrWhiteSpace(prefix)
            ? summary
            : $"{prefix} · {summary}";
    }

    private static string GetLocalOutboxDirectory() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "outbox");

    private void OnBackupClicked(object? sender, EventArgs e)
    {
        try
        {
            var saved = _localSettingsStore.Save(BuildCurrentRecord());
            var backupDir = saved.BackupDirectory;

            var dbPath = FindLocalHubDatabasePath();
            if (dbPath is null)
            {
                BackupValueLabel.TextColor = StoreThemeColors.ReviewInlineText;
                BackupValueLabel.Text =
                    "فایل پایگاه دادهٔ محلی هاب (hub.db / kandoo-hub.db) روی این دستگاه یافت نشد؛ اگر هاب روی رایانهٔ دیگری است، پشتیبان‌گیری باید روی همان دستگاه هاب اجرا شود.";
                return;
            }

            Directory.CreateDirectory(backupDir);
            var targetPath = Path.Combine(
                backupDir,
                HubStatusDataSource.BuildBackupFileName(DateTimeOffset.UtcNow));
            HubLocalBackupOperations.CreateSharedSnapshotCopy(dbPath, targetPath);

            BackupValueLabel.TextColor = StoreThemeColors.GreenInlineText;
            BackupValueLabel.Text = $"پشتیبان تازه ساخته شد: {targetPath}";
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _lastError = StorePageDiagnostics.RecordPageError(nameof(SettingsPage), exception, _settings);
            ErrorTitleLabel.Text = "خطا در پشتیبان‌گیری";
            ErrorDetailLabel.Text = exception.Message;
            CopyStatusLabel.Text = string.Empty;
            ErrorStateCard.IsVisible = true;
            BackupValueLabel.TextColor = StoreThemeColors.ReviewInlineText;
            BackupValueLabel.Text = $"پشتیبان‌گیری ناموفق بود: {exception.Message}";
        }
    }

    private async void OnRestoreBackupClicked(object? sender, EventArgs e)
    {
        var backupDir = ResolveBackupDirectory();
        if (!Directory.Exists(backupDir))
        {
            BackupValueLabel.TextColor = StoreThemeColors.ReviewInlineText;
            BackupValueLabel.Text = $"پوشهٔ پشتیبان یافت نشد: {backupDir}";
            return;
        }

        var latestBackup = Directory.EnumerateFiles(backupDir, "*.db", SearchOption.TopDirectoryOnly)
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault();
        if (latestBackup is null)
        {
            BackupValueLabel.TextColor = StoreThemeColors.ReviewInlineText;
            BackupValueLabel.Text = "هیچ فایل پشتیبانی (*.db) در مسیر انتخاب‌شده یافت نشد.";
            return;
        }

        var dbPath = FindLocalHubDatabasePath();
        if (dbPath is null)
        {
            BackupValueLabel.TextColor = StoreThemeColors.ReviewInlineText;
            BackupValueLabel.Text = "پایگاه دادهٔ محلی هاب روی این دستگاه یافت نشد؛ بازیابی فقط روی دستگاه میزبان هاب امکان‌پذیر است.";
            return;
        }

        try
        {
            HubLocalBackupOperations.ValidateSqliteBackupFile(latestBackup);
            HubLocalBackupOperations.EnsureDestinationDatabaseNotInUse(dbPath);
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _lastError = StorePageDiagnostics.RecordPageError(nameof(SettingsPage), exception, _settings);
            ErrorTitleLabel.Text = "خطا در بازیابی نسخهٔ پشتیبان";
            ErrorDetailLabel.Text = exception.Message;
            CopyStatusLabel.Text = string.Empty;
            ErrorStateCard.IsVisible = true;
            BackupValueLabel.TextColor = StoreThemeColors.ReviewInlineText;
            BackupValueLabel.Text = $"بازیابی ناموفق بود: {exception.Message}";
            return;
        }

        var firstConfirm = await DisplayAlert(
            "بازیابی از پشتیبان (تأیید اول)",
            $"آیا مطمئن هستید که اطلاعات فعلی با فایل پشتیبان زیر جایگزین شود؟\n{Path.GetFileName(latestBackup)}\nقبل از جایگزینی، یک پشتیبان ایمنی تازه ساخته می‌شود.",
            "ادامه",
            "انصراف");
        if (!firstConfirm)
        {
            return;
        }

        try
        {
            var safetyBackupPath = Path.Combine(
                backupDir,
                HubStatusDataSource.BuildBackupFileName(DateTimeOffset.UtcNow));
            HubLocalBackupOperations.CreateSharedSnapshotCopy(dbPath, safetyBackupPath);

            var secondConfirm = await DisplayAlert(
                "تأیید نهایی بازیابی",
                $"پشتیبان ایمنی در «{Path.GetFileName(safetyBackupPath)}» ذخیره شد. آیا جایگزینی نهایی اجرا شود؟",
                "بله، بازیابی شود",
                "لغو");
            if (!secondConfirm)
            {
                BackupValueLabel.TextColor = StoreThemeColors.MutedDeepText;
                BackupValueLabel.Text = $"بازیابی لغو شد. پشتیبان ایمنی حفظ شد: {safetyBackupPath}";
                return;
            }

            HubLocalBackupOperations.RestoreValidatedBackupToDatabase(latestBackup, dbPath);
            BackupValueLabel.TextColor = StoreThemeColors.GreenInlineText;
            BackupValueLabel.Text = $"بازیابی از «{Path.GetFileName(latestBackup)}» انجام شد (پشتیبان قبلی: {Path.GetFileName(safetyBackupPath)}).";
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _lastError = StorePageDiagnostics.RecordPageError(nameof(SettingsPage), exception, _settings);
            ErrorTitleLabel.Text = "خطا در بازیابی نسخهٔ پشتیبان";
            ErrorDetailLabel.Text = exception.Message;
            CopyStatusLabel.Text = string.Empty;
            ErrorStateCard.IsVisible = true;
            BackupValueLabel.TextColor = StoreThemeColors.ReviewInlineText;
            BackupValueLabel.Text = $"بازیابی ناموفق بود: {exception.Message}";
        }
    }

    private void OnSavePrinterCaptureClicked(object? sender, EventArgs e)
    {
        try
        {
            var saved = _localSettingsStore.Save(BuildCurrentRecord());
            if (saved.CaptureEnabled && !string.IsNullOrWhiteSpace(saved.CaptureDirectory))
            {
                Directory.CreateDirectory(saved.CaptureDirectory);
            }

            RefreshCaptureManifestSummary(prefix: "تنظیمات چاپگر و پوشهٔ دریافت چاپ ذخیره شد");
            CaptureQueueCountLabel.TextColor = StoreThemeColors.GreenInlineText;
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            CaptureQueueCountLabel.TextColor = StoreThemeColors.ReviewInlineText;
            CaptureQueueCountLabel.Text = $"ذخیرهٔ تنظیمات چاپ ناموفق بود: {exception.Message}";
        }
    }

    private void RefreshCaptureManifestSummary(string? prefix = null)
    {
        var captureDir = CaptureDirectoryEntry?.Text;
        var pending = StoreLocalSettingsStore.CountPendingCaptureReviewManifests(captureDir);
        var summary = FormattableString.Invariant($"چاپ‌های منتظر در پوشهٔ بازبینی: {pending:N0}");
        CaptureQueueCountLabel.TextColor = StoreThemeColors.MutedDeepText;
        CaptureQueueCountLabel.Text = string.IsNullOrWhiteSpace(prefix)
            ? summary
            : $"{prefix} · {summary}";
    }

    private string ResolveBackupDirectory()
    {
        var configured = BackupPathEntry.Text?.Trim();
        return string.IsNullOrWhiteSpace(configured)
            ? Path.Combine(_localSettingsStore.DefaultDataRoot, "backups")
            : configured;
    }

    private string? FindLocalHubDatabasePath() =>
        StoreLocalSettingsStore.FindHubDatabasePath(
            configuredDataDirectory: _localSettingsStore.DefaultDataRoot);

    private static string? TryReadRegistryDataDirectory()
    {
#if WINDOWS
        try
        {
            using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Kandoo");
            var value = key?.GetValue("DataDirectory") as string;
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
        catch
        {
            return null;
        }
#else
        return null;
#endif
    }

    // --- C-PLAT item 4: the version CHECK (the download link already exists, Decision 75) ---
    // Anonymous GET of the public releases list, only when the button is pressed. No store id,
    // token, device id or usage data is sent, and nothing is uploaded.

    private static string UpdateAssetExtension() =>
        DeviceInfo.Platform == DevicePlatform.Android ? ".apk" : ".exe";

    private string CurrentAppVersion() =>
        string.IsNullOrWhiteSpace(AppInfo.Current.VersionString)
            ? "1.0.0"
            : AppInfo.Current.VersionString;

    private async void OnCheckVersionClicked(object? sender, EventArgs e)
    {
        CheckVersionButton.IsEnabled = false;
        var current = CurrentAppVersion();
        AppVersionStatusLabel.Text = $"نسخه فعلی: {current} — در حال بررسی…";

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(AppUpdateChecker.ReleasesApiUrl));
            // GitHub's API requires a User-Agent; this names the app, not the user.
            request.Headers.TryAddWithoutValidation("User-Agent", "Kandoo-App");
            request.Headers.TryAddWithoutValidation("Accept", "application/vnd.github+json");

            using var response = await _httpClient.SendAsync(request);
            if (!response.IsSuccessStatusCode)
            {
                // 403 here is almost always the unauthenticated rate limit, not a Kandoo bug.
                AppVersionStatusLabel.Text =
                    $"بررسی ناموفق بود (کد {(int)response.StatusCode}). از دکمهٔ دانلود استفاده کنید.";
                return;
            }

            var json = await response.Content.ReadAsStringAsync();
            var info = AppUpdateChecker.Evaluate(current, json, UpdateAssetExtension());
            AppVersionStatusLabel.Text = $"نسخه فعلی: {info.CurrentVersion} — {info.StatusMessage}";
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException
            or JsonException or UriFormatException or InvalidOperationException)
        {
            _lastError = StorePageDiagnostics.RecordPageError(nameof(SettingsPage), exception, _settings);
            AppVersionStatusLabel.Text =
                $"نسخه فعلی: {current} — بررسی ممکن نشد: {StorePageDiagnostics.RedactSecrets(exception.Message)}";
        }
        finally
        {
            CheckVersionButton.IsEnabled = true;
        }
    }

    private async void OnOpenLatestReleaseClicked(object? sender, EventArgs e)
    {
        var releaseUri = new Uri(HubStatusDataSource.ManualDownloadReleaseUrl);
        try
        {
            var opened = await Launcher.Default.OpenAsync(releaseUri);
            UpdateDownloadStatusLabel.TextColor = opened ? StoreThemeColors.GreenInlineText : StoreThemeColors.MutedDeepText;
            UpdateDownloadStatusLabel.Text = opened
                ? $"صفحهٔ دانلود در مرورگر باز شد: {HubStatusDataSource.ManualDownloadReleaseUrl}"
                : $"نشانی دانلود: {HubStatusDataSource.ManualDownloadReleaseUrl}";
        }
        catch (Exception)
        {
            try
            {
                await Clipboard.Default.SetTextAsync(HubStatusDataSource.ManualDownloadReleaseUrl);
                UpdateDownloadStatusLabel.TextColor = StoreThemeColors.GreenInlineText;
                UpdateDownloadStatusLabel.Text = $"نشانی دانلود در حافظه موقت کپی شد: {HubStatusDataSource.ManualDownloadReleaseUrl}";
            }
            catch
            {
                UpdateDownloadStatusLabel.TextColor = StoreThemeColors.MutedDeepText;
                UpdateDownloadStatusLabel.Text = HubStatusDataSource.ManualDownloadReleaseUrl;
            }
        }
    }

    private async void OnOpenCrashReportClicked(object? sender, EventArgs e)
    {
        await Navigation.PushModalAsync(new CrashReportPage());
    }

    private async void OnCopyReportClicked(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_lastError))
            return;

        try
        {
            await Clipboard.Default.SetTextAsync(_lastError);
            CopyStatusLabel.Text = "گزارش خطا در حافظه موقت کپی شد.";
        }
        catch (Exception exception)
        {
            CopyStatusLabel.Text = $"کپی ناموفق: {exception.Message}";
        }
    }

    private static bool HasValidSettings(HubConnectionSettings? settings) =>
        settings is not null &&
        !string.IsNullOrWhiteSpace(settings.BaseUrl) &&
        settings.StoreId != Guid.Empty &&
        !string.IsNullOrWhiteSpace(settings.SessionToken);

    private static bool IsExpected(Exception exception) => exception is ArgumentException or
        FormatException or HttpRequestException or JsonException or InvalidOperationException or
        TaskCanceledException or IOException or InvalidDataException or UnauthorizedAccessException or CryptographicException;
}
