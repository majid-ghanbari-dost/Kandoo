using System.Security.Cryptography;
using System.Text.Json;
using Kandoo.Core;

using Kandoo.App.Logic;

namespace Kandoo.App;

public partial class SettingsPage : ContentPage, IStoreLeaveGuard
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
#if ANDROID
        SidebarHost.IsVisible = false;
        SmsStatusRow.IsVisible = false;
        BackupPathEntry.IsReadOnly = true;
        ChangeBackupFolderButton.IsVisible = true;
        KandooTopBar.Attach(this, confirmLeave: ConfirmLeaveAsync);
#else
        StoreSidebarHelper.AttachSidebar(
            this,
            SidebarHost,
            StoreSidebarSection.Settings,
            () => _settings);
#endif

        ApplyRoundedChrome();

#if ANDROID
        DiagnosticsCard.IsVisible = false;
        StatusDevDetails.IsVisible = false;
        LogsDirectoryRow.IsVisible = false;
        LogsDirectoryDivider.IsVisible = false;
#else
        // M-024 §1: developer tools are visible only in a debug build or with KANDOO_DEV=1.
        DiagnosticsCard.IsVisible = DevToolsGate.Enabled;
        // M-027 §3: the version hash, the cloud-queue detail and the log folder are developer
        // detail now; the store user keeps status, last sync, last backup and disk space, and the
        // same hidden values travel inside the copied report.
        StatusDevDetails.IsVisible = DevToolsGate.Enabled;
        LogsDirectoryRow.IsVisible = DevToolsGate.Enabled;
        LogsDirectoryDivider.IsVisible = DevToolsGate.Enabled;
#endif

        LoadLocalSettings();
#if !ANDROID
        if (DevToolsGate.Enabled)
        {
            PrefillDiagnostics();
        }
#endif

        StatusLabel.Text = HasValidSettings(_settings)
            ? "آماده بررسی وضعیت سرویس کندو."
            : "تنظیمات اتصال به سرویس کندو یافت نشد؛ ابتدا راه‌اندازی یا جفت‌سازی را انجام دهید.";
    }

    private bool HasUnsavedChanges => _loadedRecord is not null &&
        (!string.Equals(StoreNameEntry.Text, _loadedRecord.StoreName, StringComparison.Ordinal) ||
         !string.Equals(ManagerNameEntry.Text, _loadedRecord.ManagerName, StringComparison.Ordinal) ||
         !string.Equals(ManagerPhoneEntry.Text, _loadedRecord.ManagerPhone, StringComparison.Ordinal) ||
         !string.Equals(PrinterNameEntry.Text, _loadedRecord.PrinterName, StringComparison.Ordinal));

    public Task<bool> ConfirmLeaveAsync() =>
        StoreLeaveGuardPrompt.ConfirmAsync(this, HasUnsavedChanges);

#if ANDROID
    protected override bool OnBackButtonPressed()
    {
        if (!AndroidStoreBackNavigation.CanNavigateBack(this))
            return false;

        _ = AndroidStoreBackNavigation.NavigateBackAsync(this, ConfirmLeaveAsync);
        return true;
    }
#endif

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        if (DevToolsGate.Enabled)
        {
            UpdateDiagnosticsModeLabel();
        }
        StoreIdValueEntry.Text = _settings is not null && _settings.StoreId != Guid.Empty
            ? _settings.StoreId.ToString("D")
            : "ثبت نشده";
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
            ErrorStateCard, HubStatusCard, StoreProfileCard, BackupCard, PrinterCard,
            DiagnosticsCard
        };
        foreach (var card in cards)
        {
            StoreSidebarHelper.ApplyRoundedCorners(card, 12);
        }

        Border[] inputs =
        {
            RestoreButtonBorder, StoreNameBorder, ManagerNameBorder, ManagerPhoneBorder,
            StoreIdBorder,
            BackupPathBorder, BackupScheduleBorder, PrinterNameBorder,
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

    // M-024 §1: SMS/capture/default-print settings no longer have store-facing UI.
    // Their stored values are preserved verbatim across saves so internal services
    // (demo outbox, capture plumbing, per-invoice print default) keep working.
    private StoreLocalSettingsRecord? _loadedRecord;
#if ANDROID
    private string? _androidBackupTreeUri;
#endif

    private void LoadLocalSettings()
    {
        var record = _localSettingsStore.Load();
        _loadedRecord = record;
        StoreNameEntry.Text = record.StoreName;
        ManagerNameEntry.Text = record.ManagerName;
        ManagerPhoneEntry.Text = record.ManagerPhone;
        StoreIdValueEntry.Text = _settings is not null && _settings.StoreId != Guid.Empty
            ? _settings.StoreId.ToString("D")
            : "ثبت نشده";
        LogsDirectoryValueLabel.Text = Path.Combine(_localSettingsStore.DefaultDataRoot, "logs");

#if ANDROID
        if (AndroidBackupFolderPicker.TryParseTreeUri(record.BackupDirectory, out var treeUri) && treeUri is not null)
        {
            _androidBackupTreeUri = record.BackupDirectory;
            BackupPathEntry.Text = AndroidBackupFolderPicker.GetFriendlyDisplayPath(treeUri);
        }
        else
        {
            _androidBackupTreeUri = null;
            BackupPathEntry.Text = string.IsNullOrWhiteSpace(record.BackupDirectory)
                ? "پوشهٔ پیش‌فرض پشتیبان‌گیری"
                : Path.GetFileName(record.BackupDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (string.IsNullOrWhiteSpace(BackupPathEntry.Text))
                BackupPathEntry.Text = "پوشهٔ پیش‌فرض پشتیبان‌گیری";
        }
#else
        BackupPathEntry.Text = record.BackupDirectory;
#endif
        _backupScheduleLoaded = false;
        _backupSchedule = record.BackupSchedule.Contains("هفتگی", StringComparison.Ordinal)
            || record.BackupSchedule.Contains("weekly", StringComparison.OrdinalIgnoreCase)
            ? "weekly"
            : "daily";
        BackupDailyRadioButton.IsChecked = _backupSchedule == "daily";
        BackupWeeklyRadioButton.IsChecked = _backupSchedule == "weekly";
        _backupScheduleLoaded = true;

        PrinterNameEntry.Text = record.PrinterName;
    }

    private async void OnChangeBackupFolderClicked(object? sender, EventArgs e)
    {
#if ANDROID
        try
        {
            var treeUri = await AndroidBackupFolderPicker.PickAsync();
            if (treeUri is null)
                return;

            var current = _loadedRecord ?? _localSettingsStore.Load();
            var saved = _localSettingsStore.Save(current with { BackupDirectory = treeUri.ToString() });
            _loadedRecord = saved;
            _androidBackupTreeUri = saved.BackupDirectory;
            BackupPathEntry.Text = AndroidBackupFolderPicker.GetFriendlyDisplayPath(treeUri);
            BackupValueLabel.TextColor = StoreSidebarHelper.StatusGreen;
            BackupValueLabel.Text = "پوشهٔ پشتیبان در این دستگاه ذخیره شد.";
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or UnauthorizedAccessException or InvalidOperationException or System.Text.Json.JsonException or Java.Lang.SecurityException or Android.Content.ActivityNotFoundException)
        {
            BackupValueLabel.TextColor = StoreSidebarHelper.StatusReview;
            BackupValueLabel.Text = "انتخاب پوشهٔ پشتیبان انجام نشد. دوباره تلاش کنید.";
        }
#else
        await Task.CompletedTask;
#endif
    }

    private string BackupScheduleCode() => _backupSchedule;

    private void OnBackupScheduleRadioChanged(object? sender, CheckedChangedEventArgs e)
    {
        // Ignore the unchecked event and the initial state restoration.
        if (!e.Value || !_backupScheduleLoaded || sender is not RadioButton selected)
        {
            return;
        }

        _backupSchedule = ReferenceEquals(selected, BackupWeeklyRadioButton) ? "weekly" : "daily";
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
            BackupValueLabel.TextColor = StoreSidebarHelper.StatusReview;
            _lastError = StorePageDiagnostics.RecordPageError(nameof(SettingsPage), exception, _settings);
            BackupValueLabel.Text = $"ذخیرهٔ زمان‌بندی پشتیبان ناموفق بود.";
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
            BackupValueLabel.TextColor = StoreSidebarHelper.SecondaryText;
            BackupValueLabel.Text = "زمان‌بندی در تنظیمات این دستگاه ذخیره شد؛ همگام‌سازی با راه‌اندازی اولیه ناموفق بود.";
            return;
        }

        BackupValueLabel.TextColor = StoreSidebarHelper.StatusGreen;
        BackupValueLabel.Text = code == "weekly"
            ? "زمان‌بندی پشتیبان: هفتگی (ذخیره شد)."
            : "زمان‌بندی پشتیبان: روزانه (ذخیره شد).";
    }

    // UI-editable fields come from the page; the M-024-removed fields (SMS, capture,
    // default-print) carry over from the last loaded record so saving from Settings
    // never wipes internal configuration.
    private StoreLocalSettingsRecord BuildCurrentRecord() => new(
        StoreName: StoreNameEntry.Text ?? string.Empty,
        ManagerName: ManagerNameEntry.Text ?? string.Empty,
        ManagerPhone: ManagerPhoneEntry.Text ?? string.Empty,
        SmsEnabled: _loadedRecord?.SmsEnabled ?? false,
        SmsSenderLine: _loadedRecord?.SmsSenderLine ?? string.Empty,
        SmsTestPhone: _loadedRecord?.SmsTestPhone ?? string.Empty,
        BackupDirectory: BackupDirectoryForStorage(),
        BackupSchedule: StoreLocalSettingsStore.FormatSetupScheduleLabel(BackupScheduleCode()),
        DefaultPrintCustomerInvoice: _loadedRecord?.DefaultPrintCustomerInvoice ?? false,
        PrinterName: PrinterNameEntry.Text ?? string.Empty,
        CaptureEnabled: _loadedRecord?.CaptureEnabled ?? false,
        SpoolDirectory: _loadedRecord?.SpoolDirectory ?? string.Empty,
        CaptureDirectory: _loadedRecord?.CaptureDirectory ?? string.Empty);

    private string BackupDirectoryForStorage()
    {
#if ANDROID
        return _androidBackupTreeUri ?? _loadedRecord?.BackupDirectory ??
            Path.Combine(_localSettingsStore.DefaultDataRoot, "backups");
#else
        return BackupPathEntry.Text ?? string.Empty;
#endif
    }

    /// <summary>
    /// M-027 §3: the store user gets one «کپی گزارش» button. It copies the four store lines plus
    /// the developer detail that is hidden from the screen (version, cloud queue, log folder), so
    /// support still receives the full picture.
    /// </summary>
    private async void OnCopyStatusReportClicked(object? sender, EventArgs e)
    {
        try
        {
            await Clipboard.Default.SetTextAsync(BuildStatusReport());
            ReportCopiedLabel.TextColor = StoreSidebarHelper.StatusGreen;
            ReportCopiedLabel.Text = "گزارش کپی شد.";
        }
        catch (Exception)
        {
            ReportCopiedLabel.TextColor = StoreSidebarHelper.StatusReview;
            ReportCopiedLabel.Text = "کپی گزارش ناموفق بود.";
        }
    }

    private string BuildStatusReport() => string.Join(Environment.NewLine, new[]
    {
        "گزارش وضعیت کندو",
        FormattableString.Invariant($"زمان: {DateTimeOffset.Now:yyyy-MM-dd HH:mm}"),
        $"وضعیت سرویس: {ServiceStateValueLabel.Text}",
        $"آخرین همگام‌سازی: {HubLastSyncValueLabel.Text}",
        $"آخرین پشتیبان‌گیری: {HubLastBackupValueLabel.Text}",
        $"فضای خالی دیسک: {HubFreeDiskValueLabel.Text}",
        $"نسخه سرویس: {HubVersionValueLabel.Text}",
        $"نسخه برنامه: {CurrentAppVersion()}",
        $"صف همگام‌سازی ابر: {SyncChipLabel.Text} — {SyncDetailValueLabel.Text}",
        $"پوشه گزارش‌ها: {LogsDirectoryValueLabel.Text}",
        _lastError is null ? "آخرین خطا: ندارد" : $"آخرین خطا: {_lastError}"
    });

    private async void OnRefreshStatusClicked(object? sender, EventArgs e)
    {
        await RefreshStatusFromHubAsync();
    }

    private async Task RefreshStatusFromHubAsync()
    {
        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        if (!HasValidSettings(_settings))
        {
            ServiceStateValueLabel.Text = "در حال اجرا نیست";
            ServiceStateValueLabel.TextColor = StatusReviewColor;
            StatusLabel.TextColor = StoreSidebarHelper.StatusReview;
            StatusLabel.Text = "تنظیمات اتصال به سرویس کندو و نشست دستگاه لازم است.";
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

            ServiceStateValueLabel.Text = "در حال اجرا";
            ServiceStateValueLabel.TextColor = StatusGreenColor;
            HubVersionValueLabel.Text = status.VersionDisplay;
            HubLastSyncValueLabel.Text = status.LastSyncDisplay;
            HubLastBackupValueLabel.Text = status.LastBackupDisplay;
            HubFreeDiskValueLabel.Text = status.FreeDiskDisplay;
            // M-024 §1: the SMS *panel* is gone; this is only the read-only Hub status row.
            HubSmsStateValueLabel.Text = status.SmsDisplay;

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
                SyncDetailValueLabel.Text = "نقطهٔ وضعیت صف همگام‌سازی در این نسخه از سرویس کندو فعال نیست.";
            }

            StatusLabel.TextColor = StoreSidebarHelper.StatusGreen;
            StatusLabel.Text = FormattableString.Invariant(
                $"وضعیت سرویس کندو بارگذاری شد · امروز: {stats.InvoiceCount:N0} فاکتور ({stats.SalesDisplay}).");
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _lastError = StorePageDiagnostics.RecordPageError(nameof(SettingsPage), exception, _settings);
            var isOffline = exception is HttpRequestException or TaskCanceledException;
            ServiceStateValueLabel.Text = "در حال اجرا نیست";
            ServiceStateValueLabel.TextColor = StatusReviewColor;
            StatusLabel.TextColor = StoreSidebarHelper.StatusReview;
            StatusLabel.Text = isOffline
                ? HubServiceMessages.UnavailableTitle
                : "خطا در بررسی وضعیت سرویس.";
            ErrorTitleLabel.Text = isOffline
                ? HubServiceMessages.UnavailableTitle
                : HubServiceMessages.UnexpectedTitle;
            ErrorDetailLabel.Text = isOffline
                ? HubServiceMessages.UnavailableSubtitle
                : HubServiceMessages.UnexpectedSubtitle;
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
            StoreProfileStatusLabel.TextColor = StoreSidebarHelper.StatusGreen;
            StoreProfileStatusLabel.Text = "مشخصات فروشگاه و مدیر در تنظیمات محلی ذخیره شد.";
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            StoreProfileStatusLabel.TextColor = StoreSidebarHelper.StatusReview;
            _lastError = StorePageDiagnostics.RecordPageError(nameof(SettingsPage), exception, _settings);
            StoreProfileStatusLabel.Text = $"ذخیرهٔ مشخصات فروشگاه ناموفق بود.";
        }
    }

    private async void OnOpenDevicesClicked(object? sender, EventArgs e)
    {
        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        await Navigation.PushAsync(new DevicesPage(_settings));
    }

    private void OnBackupClicked(object? sender, EventArgs e)
    {
        try
        {
            var saved = _localSettingsStore.Save(BuildCurrentRecord());
            var backupDir = saved.BackupDirectory;

            var dbPath = FindLocalHubDatabasePath();
            if (dbPath is null)
            {
                BackupValueLabel.TextColor = StoreSidebarHelper.StatusReview;
                BackupValueLabel.Text =
                    "فایل پایگاه دادهٔ محلی سرویس کندو (hub.db / kandoo-hub.db) روی این دستگاه یافت نشد؛ اگر سرویس کندو روی رایانهٔ دیگری است، پشتیبان‌گیری باید روی همان دستگاه اجرا شود.";
                return;
            }

            Directory.CreateDirectory(backupDir);
            var targetPath = Path.Combine(
                backupDir,
                HubStatusDataSource.BuildBackupFileName(DateTimeOffset.UtcNow));
            HubLocalBackupOperations.CreateSharedSnapshotCopy(dbPath, targetPath);

            BackupValueLabel.TextColor = StoreSidebarHelper.StatusGreen;
            BackupValueLabel.Text = $"پشتیبان تازه ساخته شد: {targetPath}";
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _lastError = StorePageDiagnostics.RecordPageError(nameof(SettingsPage), exception, _settings);
            ErrorTitleLabel.Text = "خطا در پشتیبان‌گیری";
            ErrorDetailLabel.Text = exception.Message;
            CopyStatusLabel.Text = string.Empty;
            ErrorStateCard.IsVisible = true;
            BackupValueLabel.TextColor = StoreSidebarHelper.StatusReview;
            BackupValueLabel.Text = $"پشتیبان‌گیری ناموفق بود.";
        }
    }

    private async void OnRestoreBackupClicked(object? sender, EventArgs e)
    {
        var backupDir = ResolveBackupDirectory();
        if (!Directory.Exists(backupDir))
        {
            BackupValueLabel.TextColor = StoreSidebarHelper.StatusReview;
            BackupValueLabel.Text = $"پوشهٔ پشتیبان یافت نشد: {backupDir}";
            return;
        }

        var latestBackup = Directory.EnumerateFiles(backupDir, "*.db", SearchOption.TopDirectoryOnly)
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault();
        if (latestBackup is null)
        {
            BackupValueLabel.TextColor = StoreSidebarHelper.StatusReview;
            BackupValueLabel.Text = "هیچ فایل پشتیبانی (*.db) در مسیر انتخاب‌شده یافت نشد.";
            return;
        }

        var dbPath = FindLocalHubDatabasePath();
        if (dbPath is null)
        {
            BackupValueLabel.TextColor = StoreSidebarHelper.StatusReview;
            BackupValueLabel.Text = "پایگاه دادهٔ محلی سرویس کندو روی این دستگاه یافت نشد؛ بازیابی فقط روی دستگاه میزبان سرویس کندو امکان‌پذیر است.";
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
            BackupValueLabel.TextColor = StoreSidebarHelper.StatusReview;
            BackupValueLabel.Text = $"بازیابی ناموفق بود.";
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
                BackupValueLabel.TextColor = StoreSidebarHelper.SecondaryText;
                BackupValueLabel.Text = $"بازیابی لغو شد. پشتیبان ایمنی حفظ شد: {safetyBackupPath}";
                return;
            }

            HubLocalBackupOperations.RestoreValidatedBackupToDatabase(latestBackup, dbPath);
            BackupValueLabel.TextColor = StoreSidebarHelper.StatusGreen;
            BackupValueLabel.Text = $"بازیابی از «{Path.GetFileName(latestBackup)}» انجام شد (پشتیبان قبلی: {Path.GetFileName(safetyBackupPath)}).";
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _lastError = StorePageDiagnostics.RecordPageError(nameof(SettingsPage), exception, _settings);
            ErrorTitleLabel.Text = "خطا در بازیابی نسخهٔ پشتیبان";
            ErrorDetailLabel.Text = exception.Message;
            CopyStatusLabel.Text = string.Empty;
            ErrorStateCard.IsVisible = true;
            BackupValueLabel.TextColor = StoreSidebarHelper.StatusReview;
            BackupValueLabel.Text = $"بازیابی ناموفق بود.";
        }
    }

    private void OnSavePrinterClicked(object? sender, EventArgs e)
    {
        try
        {
            var saved = _localSettingsStore.Save(BuildCurrentRecord());
            PrinterNameEntry.Text = saved.PrinterName;
            PrinterStatusLabel.TextColor = StoreSidebarHelper.StatusGreen;
            PrinterStatusLabel.Text = "تنظیمات چاپگر ذخیره شد.";
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            PrinterStatusLabel.TextColor = StoreSidebarHelper.StatusReview;
            _lastError = StorePageDiagnostics.RecordPageError(nameof(SettingsPage), exception, _settings);
            PrinterStatusLabel.Text = $"ذخیرهٔ تنظیمات چاپگر ناموفق بود.";
        }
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
            _lastError = StorePageDiagnostics.RecordPageError(nameof(SettingsPage), exception, _settings);
            DiagnosticsStatusLabel.Text = $"ذخیره ناموفق.";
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
        catch (Exception)
        {
            DiagnosticsStatusLabel.Text = HubServiceMessages.CopyReportFailed;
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
                UpdateDownloadStatusLabel.TextColor = StoreSidebarHelper.StatusGreen;
                UpdateDownloadStatusLabel.Text = $"نشانی دانلود در حافظه موقت کپی شد: {HubStatusDataSource.ManualDownloadReleaseUrl}";
            }
            catch
            {
                UpdateDownloadStatusLabel.TextColor = StoreSidebarHelper.SecondaryText;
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
        catch (Exception)
        {
            CopyStatusLabel.Text = HubServiceMessages.CopyReportFailed;
        }
    }

    // Measured theme pairs for the service state: Review #9A3B0A on White (6.99:1) and Green
    // #256B43 on White (6.44:1) for light; the design system's DarkReview #F19B6C and DarkGreen
    // #6FD096 on DarkCard #2A221C (6.4:1 / 8.29:1) for dark, so a status never drops below 4.5:1.
    private static Color StatusReviewColor =>
        KandooTheme.Current() == AppTheme.Dark ? Color.FromArgb("#F19B6C") : StoreSidebarHelper.Review;

    private static Color StatusGreenColor =>
        KandooTheme.Current() == AppTheme.Dark ? Color.FromArgb("#6FD096") : StoreSidebarHelper.Green;

    private static bool HasValidSettings(HubConnectionSettings? settings) =>
        settings is not null &&
        !string.IsNullOrWhiteSpace(settings.BaseUrl) &&
        settings.StoreId != Guid.Empty &&
        !string.IsNullOrWhiteSpace(settings.SessionToken);

    private static bool IsExpected(Exception exception) => exception is ArgumentException or
        FormatException or HttpRequestException or JsonException or InvalidOperationException or
        TaskCanceledException or IOException or InvalidDataException or UnauthorizedAccessException or CryptographicException;
}
