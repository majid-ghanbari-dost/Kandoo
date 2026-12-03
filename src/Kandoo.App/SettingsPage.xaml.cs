using System.Security.Cryptography;
using System.Text.Json;
using Kandoo.Core;

namespace Kandoo.App;

public partial class SettingsPage : ContentPage
{
    private readonly HttpClient _httpClient = StoreSidebarHelper.CreateHubHttpClient();
    private readonly SharedTokenFile _tokenFile = new();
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
        PrefillDiagnostics();

        StatusLabel.Text = HasValidSettings(_settings)
            ? "آماده بررسی وضعیت هاب."
            : "تنظیمات اتصال به هاب یافت نشد؛ ابتدا راه‌اندازی یا جفت‌سازی را انجام دهید.";
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        UpdateDiagnosticsModeLabel();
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
            ErrorStateCard, HubStatusCard, StoreProfileCard, SmsCard, BackupCard, PrinterCaptureCard,
            DiagnosticsCard
        };
        foreach (var card in cards)
        {
            StoreSidebarHelper.ApplyRoundedCorners(card, 12);
        }

        Border[] inputs =
        {
            RestoreButtonBorder, StoreNameBorder, ManagerNameBorder, ManagerPhoneBorder,
            StoreIdBorder, SmsApiKeyBorder, SmsSenderLineBorder, SmsTestPhoneBorder,
            BackupPathBorder, BackupScheduleBorder, PrinterNameBorder, SpoolDirBorder, CaptureDirBorder,
            DiagnosticsHubUrlBorder, DiagnosticsStoreIdBorder, DiagnosticsTokenBorder
        };
        foreach (var border in inputs)
        {
            StoreSidebarHelper.ApplyRoundedCorners(border, 8);
        }

        StoreSidebarHelper.ApplyRoundedCorners(SyncChipBadge, 6);
    }

    private bool _backupScheduleLoaded;
    private string _backupSchedule = "daily";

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
        _backupScheduleLoaded = false;
        _backupSchedule = record.BackupSchedule.Contains("هفتگی", StringComparison.Ordinal)
            || record.BackupSchedule.Contains("weekly", StringComparison.OrdinalIgnoreCase)
            ? "weekly"
            : "daily";
        UpdateBackupScheduleDisplay();
        _backupScheduleLoaded = true;

        DefaultPrintCheckBox.IsChecked = record.DefaultPrintCustomerInvoice;
        PrinterNameEntry.Text = record.PrinterName;
        CaptureEnabledCheckBox.IsChecked = record.CaptureEnabled;
        SpoolDirectoryEntry.Text = record.SpoolDirectory;
        CaptureDirectoryEntry.Text = record.CaptureDirectory;
    }

    private void UpdateBackupScheduleDisplay()
    {
        // Use a real Button.Text value rather than a transparent native Picker overlay.
        // WinUI's collapsed Picker can report a selection while rendering an empty value.
        BackupScheduleButton.Text = _backupSchedule == "weekly" ? "هفتگی    ⌄" : "روزانه    ⌄";
    }

    private string BackupScheduleCode() => _backupSchedule;

    private async void OnBackupScheduleClicked(object? sender, EventArgs e)
    {
        var selected = await DisplayActionSheet(
            "زمان‌بندی پشتیبان‌گیری",
            "انصراف",
            null,
            "روزانه",
            "هفتگی");

        if (selected == "روزانه")
        {
            _backupSchedule = "daily";
        }
        else if (selected == "هفتگی")
        {
            _backupSchedule = "weekly";
        }
        else
        {
            return;
        }

        UpdateBackupScheduleDisplay();
        PersistBackupScheduleChoice();
    }

    private void PersistBackupScheduleChoice()
    {
        if (!_backupScheduleLoaded)
        {
            return;
        }

        // Persist the choice immediately; this card has no separate save button.
        var code = BackupScheduleCode();
        try
        {
            _localSettingsStore.Save(BuildCurrentRecord());
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            BackupValueLabel.TextColor = StoreSidebarHelper.Review;
            BackupValueLabel.Text = $"ذخیرهٔ زمان‌بندی پشتیبان ناموفق بود: {exception.Message}";
            return;
        }

        try
        {
            var setupStore = new SetupConfigurationStore(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
            var current = setupStore.Load();
            if (current is not null && current.BackupSchedule != code)
            {
                setupStore.Save(SetupConfiguration.Create(
                    current.StoreName, current.ManagerName, current.ManagerPhone,
                    current.BackupDirectory, code));
            }
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            // Best effort only; the local store already holds the choice.
            BackupValueLabel.TextColor = StoreSidebarHelper.MutedInk;
            BackupValueLabel.Text = "زمان‌بندی در تنظیمات این دستگاه ذخیره شد؛ همگام‌سازی با راه‌اندازی اولیه ناموفق بود.";
            return;
        }

        BackupValueLabel.TextColor = StoreSidebarHelper.Green;
        BackupValueLabel.Text = code == "weekly"
            ? "زمان‌بندی پشتیبان: هفتگی (ذخیره شد)."
            : "زمان‌بندی پشتیبان: روزانه (ذخیره شد).";
    }

    private StoreLocalSettingsRecord BuildCurrentRecord() => new(
        StoreName: StoreNameEntry.Text ?? string.Empty,
        ManagerName: ManagerNameEntry.Text ?? string.Empty,
        ManagerPhone: ManagerPhoneEntry.Text ?? string.Empty,
        SmsEnabled: SmsEnabledCheckBox.IsChecked,
        SmsSenderLine: SmsSenderLineEntry.Text ?? string.Empty,
        SmsTestPhone: SmsTestPhoneEntry.Text ?? string.Empty,
        BackupDirectory: BackupPathEntry.Text ?? string.Empty,
        BackupSchedule: StoreLocalSettingsStore.FormatSetupScheduleLabel(BackupScheduleCode()),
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
            StatusLabel.TextColor = StoreSidebarHelper.Review;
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
                SyncChipBadge.BackgroundColor = StoreSidebarHelper.MutedInk;
                SyncDetailValueLabel.Text = "نقطهٔ وضعیت صف همگام‌سازی در این نسخه از هاب فعال نیست.";
            }

            StatusLabel.TextColor = StoreSidebarHelper.Green;
            StatusLabel.Text = FormattableString.Invariant(
                $"وضعیت هاب بارگذاری شد · امروز: {stats.InvoiceCount:N0} فاکتور ({stats.SalesDisplay}).");
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _lastError = StorePageDiagnostics.RecordPageError(nameof(SettingsPage), exception, _settings);
            var isOffline = exception is HttpRequestException or TaskCanceledException;
            StatusLabel.TextColor = StoreSidebarHelper.Review;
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
            StoreProfileStatusLabel.TextColor = StoreSidebarHelper.Green;
            StoreProfileStatusLabel.Text = "مشخصات فروشگاه و مدیر در تنظیمات محلی ذخیره شد.";
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            StoreProfileStatusLabel.TextColor = StoreSidebarHelper.Review;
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
            OutboxValueLabel.TextColor = StoreSidebarHelper.Green;
            OutboxValueLabel.Text = hadKeyInput
                ? "خط فرستنده ذخیره شد. کلید دسترسی در رابط کاربری ذخیره یا بازنمایش نمی‌شود؛ کلید درگاه فقط در تنظیمات امن میزبان هاب نگه‌داری می‌شود."
                : "تنظیمات پیامک در این دستگاه ذخیره شد.";
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            OutboxValueLabel.TextColor = StoreSidebarHelper.Review;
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
            OutboxValueLabel.TextColor = StoreSidebarHelper.Review;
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
            OutboxValueLabel.TextColor = StoreSidebarHelper.Review;
            OutboxValueLabel.Text = $"ثبت پیامک آزمایشی ناموفق بود: {exception.Message}";
        }
    }

    private void RefreshLocalOutboxSummary(string? prefix = null)
    {
        var outboxFile = Path.Combine(GetLocalOutboxDirectory(), "demo-sms.log");
        var count = File.Exists(outboxFile) ? File.ReadAllLines(outboxFile).Length : 0;
        var summary = FormattableString.Invariant($"تعداد پیامک‌های ثبت‌شده در outbox محلی: {count:N0}");
        OutboxValueLabel.TextColor = StoreSidebarHelper.MutedInk;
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
                BackupValueLabel.TextColor = StoreSidebarHelper.Review;
                BackupValueLabel.Text =
                    "فایل پایگاه دادهٔ محلی هاب (hub.db / kandoo-hub.db) روی این دستگاه یافت نشد؛ اگر هاب روی رایانهٔ دیگری است، پشتیبان‌گیری باید روی همان دستگاه هاب اجرا شود.";
                return;
            }

            Directory.CreateDirectory(backupDir);
            var targetPath = Path.Combine(
                backupDir,
                HubStatusDataSource.BuildBackupFileName(DateTimeOffset.UtcNow));
            HubLocalBackupOperations.CreateSharedSnapshotCopy(dbPath, targetPath);

            BackupValueLabel.TextColor = StoreSidebarHelper.Green;
            BackupValueLabel.Text = $"پشتیبان تازه ساخته شد: {targetPath}";
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _lastError = StorePageDiagnostics.RecordPageError(nameof(SettingsPage), exception, _settings);
            ErrorTitleLabel.Text = "خطا در پشتیبان‌گیری";
            ErrorDetailLabel.Text = exception.Message;
            CopyStatusLabel.Text = string.Empty;
            ErrorStateCard.IsVisible = true;
            BackupValueLabel.TextColor = StoreSidebarHelper.Review;
            BackupValueLabel.Text = $"پشتیبان‌گیری ناموفق بود: {exception.Message}";
        }
    }

    private async void OnRestoreBackupClicked(object? sender, EventArgs e)
    {
        var backupDir = ResolveBackupDirectory();
        if (!Directory.Exists(backupDir))
        {
            BackupValueLabel.TextColor = StoreSidebarHelper.Review;
            BackupValueLabel.Text = $"پوشهٔ پشتیبان یافت نشد: {backupDir}";
            return;
        }

        var latestBackup = Directory.EnumerateFiles(backupDir, "*.db", SearchOption.TopDirectoryOnly)
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault();
        if (latestBackup is null)
        {
            BackupValueLabel.TextColor = StoreSidebarHelper.Review;
            BackupValueLabel.Text = "هیچ فایل پشتیبانی (*.db) در مسیر انتخاب‌شده یافت نشد.";
            return;
        }

        var dbPath = FindLocalHubDatabasePath();
        if (dbPath is null)
        {
            BackupValueLabel.TextColor = StoreSidebarHelper.Review;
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
            BackupValueLabel.TextColor = StoreSidebarHelper.Review;
            BackupValueLabel.Text = $"بازیابی ناموفق بود: {exception.Message}";
            return;
        }

        var firstConfirm = await KandooDialog.ShowAsync(
            this,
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

            var secondConfirm = await KandooDialog.ShowAsync(
                this,
                "تأیید نهایی بازیابی",
                $"پشتیبان ایمنی در «{Path.GetFileName(safetyBackupPath)}» ذخیره شد. آیا جایگزینی نهایی اجرا شود؟",
                "بله، بازیابی شود",
                "لغو");
            if (!secondConfirm)
            {
                BackupValueLabel.TextColor = StoreSidebarHelper.MutedInk;
                BackupValueLabel.Text = $"بازیابی لغو شد. پشتیبان ایمنی حفظ شد: {safetyBackupPath}";
                return;
            }

            HubLocalBackupOperations.RestoreValidatedBackupToDatabase(latestBackup, dbPath);
            BackupValueLabel.TextColor = StoreSidebarHelper.Green;
            BackupValueLabel.Text = $"بازیابی از «{Path.GetFileName(latestBackup)}» انجام شد (پشتیبان قبلی: {Path.GetFileName(safetyBackupPath)}).";
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _lastError = StorePageDiagnostics.RecordPageError(nameof(SettingsPage), exception, _settings);
            ErrorTitleLabel.Text = "خطا در بازیابی نسخهٔ پشتیبان";
            ErrorDetailLabel.Text = exception.Message;
            CopyStatusLabel.Text = string.Empty;
            ErrorStateCard.IsVisible = true;
            BackupValueLabel.TextColor = StoreSidebarHelper.Review;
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
            CaptureQueueCountLabel.TextColor = StoreSidebarHelper.Green;
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            CaptureQueueCountLabel.TextColor = StoreSidebarHelper.Review;
            CaptureQueueCountLabel.Text = $"ذخیرهٔ تنظیمات چاپ ناموفق بود: {exception.Message}";
        }
    }

    private void RefreshCaptureManifestSummary(string? prefix = null)
    {
        var captureDir = CaptureDirectoryEntry?.Text;
        var pending = StoreLocalSettingsStore.CountPendingCaptureReviewManifests(captureDir);
        var summary = FormattableString.Invariant($"چاپ‌های منتظر در پوشهٔ بازبینی: {pending:N0}");
        CaptureQueueCountLabel.TextColor = StoreSidebarHelper.MutedInk;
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

    // ---------- Diagnostics & developer tools (PO 2026-12-01 §4 relocation) ----------

    private void PrefillDiagnostics()
    {
        var resolved = HubConnectionResolver.Resolve();
        DiagnosticsHubUrlEntry.Text = resolved?.BaseUrl ?? HubConnectionResolver.LoadHubBaseUrl() ?? string.Empty;
        DiagnosticsStoreIdEntry.Text = resolved is not null && resolved.StoreId != Guid.Empty
            ? resolved.StoreId.ToString("D")
            : string.Empty;
        // The session token is never echoed into the entry; leaving it empty keeps the stored one.
        DiagnosticsTokenEntry.Text = string.Empty;
        UpdateDiagnosticsModeLabel();
    }

    private void UpdateDiagnosticsModeLabel()
    {
        var saved = ReviewModeStore.GetSaved();
        if (saved == "demo")
        {
            DiagnosticsModeLabel.Text = "دادهٔ نمایشی فعال است؛ صف بازبینی نمایشی نمایش داده می‌شود.";
        }
        else if (saved == "real")
        {
            DiagnosticsModeLabel.Text = "دادهٔ واقعی Hub فعال است.";
        }
        else
        {
            DiagnosticsModeLabel.Text = HubConnectionResolver.Resolve() is not null
                ? "دادهٔ واقعی Hub (نشست ذخیره‌شده) فعال است."
                : "دادهٔ نمایشی فعال است؛ نشست Hub ذخیره نشده است.";
        }
    }

    private void OnDiagnosticsDemoClicked(object? sender, EventArgs e)
    {
        ReviewModeStore.Save(real: false);
        UpdateDiagnosticsModeLabel();
        DiagnosticsStatusLabel.Text = "دادهٔ نمایشی فعال شد. صفحهٔ اصلی را دوباره باز کنید.";
    }

    private void OnDiagnosticsRealClicked(object? sender, EventArgs e)
    {
        ReviewModeStore.Save(real: true);
        UpdateDiagnosticsModeLabel();
        DiagnosticsStatusLabel.Text = HubConnectionResolver.Resolve() is not null
            ? "دادهٔ واقعی فعال شد. صفحهٔ اصلی را دوباره باز کنید."
            : "دادهٔ واقعی انتخاب شد، اما نشست Hub ذخیره نشده؛ ابتدا اتصال دستی یا جفت‌سازی را انجام دهید.";
    }

    private bool TryReadManualSettings(out HubConnectionSettings? settings)
    {
        settings = null;
        var baseUrl = DiagnosticsHubUrlEntry.Text?.Trim();
        var storeIdText = DiagnosticsStoreIdEntry.Text?.Trim();
        var token = DiagnosticsTokenEntry.Text;

        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            DiagnosticsStatusLabel.Text = "نشانی Hub باید http/https مطلق باشد.";
            return false;
        }

        if (!Guid.TryParse(storeIdText, out var storeId) || storeId == Guid.Empty)
        {
            DiagnosticsStatusLabel.Text = "شناسهٔ فروشگاه معتبر نیست.";
            return false;
        }

        // Empty token keeps the stored session; typing a token replaces it.
        if (string.IsNullOrWhiteSpace(token))
        {
            var existing = HubConnectionResolver.Resolve();
            if (existing is not null && existing.SessionToken is { Length: > 0 })
            {
                settings = new HubConnectionSettings(uri.AbsoluteUri.TrimEnd('/'), storeId, existing.SessionToken);
                return true;
            }

            DiagnosticsStatusLabel.Text = "نشست دستگاه را وارد کنید.";
            return false;
        }

        settings = new HubConnectionSettings(uri.AbsoluteUri.TrimEnd('/'), storeId, token.Trim());
        return true;
    }

    private void OnDiagnosticsSaveClicked(object? sender, EventArgs e)
    {
        if (!TryReadManualSettings(out var settings))
        {
            return;
        }

        try
        {
            HubConnectionResolver.SaveHubBaseUrl(settings!.BaseUrl);
            _tokenFile.Save(new DeviceTokenRecord(settings.SessionToken, settings.StoreId));
            _settings = settings;
            ReviewModeStore.Save(real: true);
            DiagnosticsTokenEntry.Text = string.Empty;
            UpdateDiagnosticsModeLabel();
            DiagnosticsStatusLabel.Text = "اتصال ذخیره شد؛ دادهٔ واقعی فعال شد.";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            DiagnosticsStatusLabel.Text = $"ذخیره ناموفق: {exception.Message}";
        }
    }

    private async void OnDiagnosticsTestClicked(object? sender, EventArgs e)
    {
        if (!TryReadManualSettings(out var settings))
        {
            return;
        }

        DiagnosticsStatusLabel.Text = "در حال بررسی اتصال…";
        try
        {
            var source = new HubReviewQueueDataSource(StoreSidebarHelper.CreateHubHttpClient(), settings!);
            var rows = await source.LoadAsync(CancellationToken.None);
            DiagnosticsStatusLabel.Text = FormattableString.Invariant($"اتصال برقرار است؛ {rows.Count} مورد در صف بازبینی.");
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _lastError = StorePageDiagnostics.RecordPageError(nameof(SettingsPage), exception, settings);
            DiagnosticsStatusLabel.Text = $"اتصال ناموفق: {StorePageDiagnostics.RedactSecrets(exception.Message)}";
        }
    }

    private async void OnDiagnosticsStatesClicked(object? sender, EventArgs e)
    {
        await Navigation.PushAsync(new StatesPage());
    }

    private async void OnDiagnosticsCopyBundleClicked(object? sender, EventArgs e)
    {
        try
        {
            var crash = AppCrashReports.Store.LoadLastReport();
            var bundle = StorePageDiagnostics.Default.BuildSummaryBundle(
                crash,
                hubBaseUrl: _settings?.BaseUrl,
                storeId: _settings?.StoreId,
                appVersion: typeof(SettingsPage).Assembly.GetName().Version?.ToString(),
                maxTailLines: 40);
            await Clipboard.Default.SetTextAsync(bundle);
            DiagnosticsStatusLabel.Text = "گزارش عیب‌یابی در حافظه موقت کپی شد.";
        }
        catch (Exception exception)
        {
            DiagnosticsStatusLabel.Text = $"کپی ناموفق: {exception.Message}";
        }
    }

    private async void OnChangeRoleClicked(object? sender, EventArgs e)
    {
        var profiles = new PreferencesUserProfileStore();
        await Navigation.PushModalAsync(new RoleSelectionPage(profiles, profiles.Load()));
    }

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
            UpdateDownloadStatusLabel.TextColor = opened ? StoreSidebarHelper.Green : StoreSidebarHelper.MutedInk;
            UpdateDownloadStatusLabel.Text = opened
                ? $"صفحهٔ دانلود در مرورگر باز شد: {HubStatusDataSource.ManualDownloadReleaseUrl}"
                : $"نشانی دانلود: {HubStatusDataSource.ManualDownloadReleaseUrl}";
        }
        catch (Exception)
        {
            try
            {
                await Clipboard.Default.SetTextAsync(HubStatusDataSource.ManualDownloadReleaseUrl);
                UpdateDownloadStatusLabel.TextColor = StoreSidebarHelper.Green;
                UpdateDownloadStatusLabel.Text = $"نشانی دانلود در حافظه موقت کپی شد: {HubStatusDataSource.ManualDownloadReleaseUrl}";
            }
            catch
            {
                UpdateDownloadStatusLabel.TextColor = StoreSidebarHelper.MutedInk;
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
