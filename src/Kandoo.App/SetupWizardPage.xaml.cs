namespace Kandoo.App;

using System.Diagnostics;
using System.ComponentModel;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Kandoo.App.Logic;

public partial class SetupWizardPage : ContentPage
{
    private readonly IUserProfileStore _profiles;
    private readonly SharedTokenFile _tokenFile = new();
    private readonly SetupConfigurationStore _configurationStore = new(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
    private HttpClient _http = new();
    private string? _lastError;
    private HubSupervisor? _hubProcess;
    private string? _hubBaseUrl;
    private LocalUserProfile? _shopProfile;
    private DeviceTokenRecord? _pendingToken;
    private Task? _setupTask;
    private readonly SetupDemoVerification _verification = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "outbox"));

    // PO-01: the stepper and the status line are painted in code with the colours of the theme that
    // was active when they were painted. These remember what was painted so it can be painted
    // again after a Moon/Sun switch.
    private int _currentStep = 1;
    private bool _statusIsError;

    // C-95: Hub port is chosen dynamically per run (free localhost port)
    // so this run never conflicts with a Hub from a previous run.

    public SetupWizardPage(IUserProfileStore profiles)
    {
        _profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
        // _http.BaseAddress is set dynamically in ConfigureShopAsync after a
        // free port is chosen for this run.
        InitializeComponent();
        KandooTopBar.Attach(this);
        _backupDirectoryValue = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Kandoo", "backups");
        BackupPathEntry.IsReadOnly = true;
        BackupPathEntry.Text = BackupFolderPicker.GetDisplayPath(_backupDirectoryValue);
        // Defect 13: the visible radio group shows the current choice; restore a previously
        // saved one so re-running setup does not silently reset it.
        var savedSchedule = _configurationStore.Load()?.BackupSchedule;
        BackupDailyRadioButton.IsChecked = savedSchedule != "weekly";
        BackupWeeklyRadioButton.IsChecked = savedSchedule == "weekly";

        // Board (Setup.dc.html): inputs get a 1 px #C9B88E border that becomes 2 px honey while focused.
        WireFieldFocus(StoreNameEntry, StoreNameBorder);
        WireFieldFocus(ManagerNameEntry, ManagerNameBorder);
        WireFieldFocus(ManagerPhoneEntry, ManagerPhoneBorder);
        WireFieldFocus(DemoCodeEntry, DemoCodeBorder);
        WireFieldFocus(BackupPathEntry, BackupPathBorder);

        SetStep(1);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (Application.Current is { } app)
        {
            app.RequestedThemeChanged -= OnThemeChanged;
            app.RequestedThemeChanged += OnThemeChanged;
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
    /// PO-01 root cause (screens 34, 35): the stepper captions and the status line took their
    /// colour from the theme at the moment they were painted. After the operator pressed the
    /// Moon/Sun toggle they kept the previous theme's text colour on the new theme's page (dark
    /// ink on the dark page, cream on the cream page), so the step names vanished. They are
    /// painted again on every theme change.
    /// </summary>
    private void OnThemeChanged(object? sender, AppThemeChangedEventArgs e) =>
        Dispatcher.Dispatch(() =>
        {
            SetStep(_currentStep);
            if (StatusLabel.IsVisible)
            {
                StatusLabel.TextColor = _statusIsError ? ThemedErrorText : ThemedStatusMuted;
            }
        });

    /// <summary>Responsive column (PO 2026-12-01 §2 responsive behaviour): the board column is
    /// 560 px on wide windows and shrinks on narrow ones instead of clipping. The setup window
    /// enforces 800 x 600 minimum, so this also covers the min frame.</summary>
    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width > 0 && ContentColumn is not null)
        {
            ContentColumn.WidthRequest = Math.Max(280, Math.Min(560, width - 64));
        }
    }

    private static readonly Color HoneyColor = Color.FromArgb("#F2A900");
    private static readonly Color WaxColor = Color.FromArgb("#F5E9C8");
    private static readonly Color GreenColor = Color.FromArgb("#256B43");
    private static readonly Color InkColor = Color.FromArgb("#2B1D0E");
    private static readonly Color CreamColor = Color.FromArgb("#FFF8E7");
    private static readonly Color MutedColor = Color.FromArgb("#6B5A3E");

    // Dark counterparts (M-016 keeps dark mode). The boards define no dark values;
    // these mirror the Dark* tokens in DesignTokens.xaml and are contrast-tested.
    private static readonly Color DarkWaxColor = Color.FromArgb("#3D3225");
    private static readonly Color DarkTextColor = Color.FromArgb("#F4EBDD");
    private static readonly Color DarkMutedColor = Color.FromArgb("#B9AC93");
    private static readonly Color DarkMutedDeepColor = Color.FromArgb("#CDBC9F");
    private static readonly Color DarkBorderColor = Color.FromArgb("#8C7A68"); // matches DesignTokens DarkBorder (WCAG 1.4.11, >= 3:1)
    private static readonly Color DarkReviewColor = Color.FromArgb("#F19B6C");
    private static readonly Color LightBorderStrongColor = Color.FromArgb("#C9B88E");
    private static readonly Color ReviewLightColor = Color.FromArgb("#9A3B0A");
    private static readonly Color MutedDeepLightColor = Color.FromArgb("#5A4630");

    private static bool IsDark => KandooTheme.Current() == AppTheme.Dark;
    private static Color ThemedUpcomingCircle => IsDark ? DarkWaxColor : WaxColor;
    private static Color ThemedUpcomingText => IsDark ? DarkMutedColor : MutedColor;
    private static Color ThemedBodyText => IsDark ? DarkTextColor : InkColor;
    // M-030 §2 (PO ruling): stepper titles — ACTIVE step primary text colour, every OTHER step
    // (done and upcoming) secondary text colour, both >= 4.5:1 in both themes.
    private static Color ThemedSecondaryText => IsDark ? DarkMutedDeepColor : MutedDeepLightColor;
    private static Color ThemedRestingStroke => IsDark ? DarkBorderColor : LightBorderStrongColor;
    private static Color ThemedErrorText => IsDark ? DarkReviewColor : ReviewLightColor;
    private static Color ThemedStatusMuted => IsDark ? DarkMutedDeepColor : MutedDeepLightColor;

    private static readonly string[] PersianDigits = { "۱", "۲", "۳" };

    private static void WireFieldFocus(Entry entry, Border border)
    {
        entry.Focused += (_, _) =>
        {
            border.Stroke = HoneyColor;
            border.StrokeThickness = 2;
        };
        entry.Unfocused += (_, _) =>
        {
            border.Stroke = ThemedRestingStroke;
            border.StrokeThickness = 1;
        };
    }

    /// <summary>Shows step <paramref name="step"/> (1-based) and paints the stepper (spec §2):
    /// done = green with check, active = honey with ink number, upcoming = wax outline.</summary>
    private void SetStep(int step)
    {
        _currentStep = step;
        Step1Panel.IsVisible = step == 1;
        Step2Panel.IsVisible = step == 2;
        Step3Panel.IsVisible = step == 3;

        var circles = new[] { Step1Circle, Step2Circle, Step3Circle };
        var numbers = new[] { Step1Number, Step2Number, Step3Number };
        var captions = new[] { Step1Caption, Step2Caption, Step3Caption };
        for (var i = 0; i < 3; i++)
        {
            var n = i + 1;
            if (n < step) // done
            {
                circles[i].BackgroundColor = GreenColor;
                circles[i].StrokeThickness = 0;
                numbers[i].Text = "✓";
                numbers[i].TextColor = CreamColor;
                numbers[i].FontFamily = "Vazirmatn-Bold";
                captions[i].TextColor = ThemedSecondaryText;
                captions[i].FontFamily = "Vazirmatn-Bold";
            }
            else if (n == step) // active
            {
                circles[i].BackgroundColor = HoneyColor;
                circles[i].StrokeThickness = 0;
                numbers[i].Text = PersianDigits[i];
                numbers[i].TextColor = InkColor;
                numbers[i].FontFamily = "Vazirmatn-Bold";
                captions[i].TextColor = ThemedBodyText;
                captions[i].FontFamily = "Vazirmatn-Bold";
            }
            else // upcoming
            {
                circles[i].BackgroundColor = ThemedUpcomingCircle;
                circles[i].StrokeThickness = 0;
                numbers[i].Text = PersianDigits[i];
                numbers[i].TextColor = ThemedUpcomingText;
                numbers[i].FontFamily = "Vazirmatn";
                captions[i].TextColor = ThemedSecondaryText;
                captions[i].FontFamily = "Vazirmatn";
            }
        }
    }

    private void ShowStatus(string message, bool isError = false)
    {
        _statusIsError = isError;
        StatusLabel.Text = message;
        StatusLabel.TextColor = isError ? ThemedErrorText : ThemedStatusMuted;
        StatusLabel.IsVisible = true;
    }

    private static Color ThemedDisabledBackground => IsDark ? DarkWaxColor : WaxColor;

    /// <summary>Spec §2: disabled state is visibly lighter (wax fill, muted text).</summary>
    private static void ShowButtonDisabledVisual(Button button)
    {
        button.BackgroundColor = ThemedDisabledBackground;
        button.TextColor = ThemedUpcomingText;
        button.BorderColor = ThemedDisabledBackground;
        button.BorderWidth = 0;
    }

    private static void ShowButtonEnabledVisual(Button button, bool isWizardPrimary)
    {
        if (isWizardPrimary)
        {
            button.BackgroundColor = HoneyColor;
            button.TextColor = InkColor;
            button.BorderWidth = 0;
        }
        else
        {
            button.BackgroundColor = Colors.Transparent;
            button.TextColor = ThemedBodyText;
            button.BorderColor = ThemedBodyText;
            button.BorderWidth = 1;
        }
    }

    private void SetFieldError(Label error, string message)
    {
        error.Text = message;
        error.IsVisible = true;
    }

    private static void ClearFieldError(Label error)
    {
        error.Text = string.Empty;
        error.IsVisible = false;
    }

    private void AdvanceToStep2()
    {
        SetStep(2);
        UpdateDemoCodeChip();
        ShowStatus("مرحله ۲: کد نمایشی را وارد کنید.");
    }

    private void AdvanceToStep3()
    {
        SetStep(3);
        ShowStatus("مرحله ۳: مسیر و برنامه پشتیبان را انتخاب کنید.");
    }

    private void UpdateDemoCodeChip()
    {
        var code = _verification.CurrentDemoCode;
        DemoCodeText.Text = code ?? "······";
        DemoCodeChip.IsVisible = true;
    }

    private void OnStartShopClicked(object? sender, EventArgs e)
    {
        ClearFieldError(StoreNameError);
        ClearFieldError(ManagerNameError);
        ClearFieldError(ManagerPhoneError);

        var storeName = StoreNameEntry.Text?.Trim() ?? string.Empty;
        var managerName = ManagerNameEntry.Text?.Trim() ?? string.Empty;
        var managerPhone = ManagerPhoneEntry.Text?.Trim() ?? string.Empty;

        var hasError = false;
        if (string.IsNullOrWhiteSpace(storeName))
        {
            SetFieldError(StoreNameError, "نام فروشگاه را وارد کنید.");
            hasError = true;
        }

        if (string.IsNullOrWhiteSpace(managerName))
        {
            SetFieldError(ManagerNameError, "نام مدیر را وارد کنید.");
            hasError = true;
        }

        if (string.IsNullOrWhiteSpace(managerPhone))
        {
            SetFieldError(ManagerPhoneError, "شماره موبایل مدیر را وارد کنید.");
            hasError = true;
        }

        if (hasError)
        {
            ShowStatus("موارد مشخص‌شده را کامل کنید.", isError: true);
            return;
        }

        try
        {
            _verification.Send(managerPhone);
            _lastError = null;
            CopyReportButton.IsVisible = false;
            AdvanceToStep2();
            // Start now, without blocking the code entry step.
            SetupActivityIndicator.IsRunning = true;
            SetupActivityIndicator.IsVisible = true;
            SetupProgressCaption.IsVisible = true;
            _setupTask = InitializeInBackgroundAsync(storeName);
        }
        catch (ArgumentException)
        {
            SetFieldError(ManagerPhoneError, "شماره موبایل معتبر نیست؛ مثال: ۰۹۱۲۳۴۵۶۷۸۹");
            ShowStatus("شماره موبایل را درست وارد کنید.", isError: true);
        }
        catch (Exception exception) when (IsExpected(exception) || exception is UnauthorizedAccessException)
        {
            // PO-12: the technical detail goes behind «کپی گزارش خطا», never on the screen.
            _lastError = exception.Message;
            ShowStatus("کد نمایشی در صندوق خروجی نوشته نشد. «کپی گزارش خطا» را بزنید.", isError: true);
            CopyReportButton.IsVisible = true;
        }
    }

    private void OnResendCodeClicked(object? sender, EventArgs e)
    {
        ClearFieldError(DemoCodeError);
        try
        {
            _verification.Send(ManagerPhoneEntry.Text ?? string.Empty);
            DemoCodeEntry.Text = string.Empty;
            UpdateDemoCodeChip();
            ShowStatus("کد نمایشی جدید ساخته شد؛ کد نمایش‌داده‌شده را وارد کنید.");
        }
        catch (ArgumentException)
        {
            ShowStatus("شماره موبایل معتبر نیست؛ به مرحله ۱ برگردید و شماره را اصلاح کنید.", isError: true);
        }
        catch (Exception exception) when (IsExpected(exception) || exception is UnauthorizedAccessException)
        {
            _lastError = exception.Message;
            ShowStatus("نوشتن کد نمایشی ناموفق بود. «کپی گزارش خطا» را بزنید.", isError: true);
            CopyReportButton.IsVisible = true;
        }
    }

    private void OnFillDemoCodeClicked(object? sender, EventArgs e)
    {
        var code = _verification.CurrentDemoCode;
        if (string.IsNullOrEmpty(code))
        {
            ShowStatus("کد فعالی وجود ندارد؛ «ارسال دوباره کد» را بزنید.", isError: true);
            return;
        }

        DemoCodeEntry.Text = code;
        ClearFieldError(DemoCodeError);
        ShowStatus("کد نمایشی پر شد؛ «تأیید کد» را بزنید.");
    }

    private async void OnVerifyCodeClicked(object? sender, EventArgs e)
    {
        ClearFieldError(DemoCodeError);
        if (!_verification.Verify(DemoCodeEntry.Text))
        {
            SetFieldError(DemoCodeError, "کد نمایشی نادرست یا منقضی است؛ در صورت نیاز کد جدید بگیرید.");
            ShowStatus("کد تأیید نشد.", isError: true);
            return;
        }

        VerifyCodeButton.IsEnabled = false;
        ResendCodeButton.IsEnabled = false;
        FillDemoCodeButton.IsEnabled = false;
        ShowButtonDisabledVisual(VerifyCodeButton);
        ShowButtonDisabledVisual(ResendCodeButton);
        ShowButtonDisabledVisual(FillDemoCodeButton);
        try
        {
            // PO-12: «هاب» is a technical word; the store sees the service name it already knows.
            ShowStatus("کد نمایشی پذیرفته شد؛ در انتظار راه‌اندازی سرویس کندو…");
            // A faulted background setup (a slow first Hub boot that outlasted the wait budget)
            // must not brick the wizard: restart it, so every «تأیید کد» is a real retry.
            if (_setupTask?.IsFaulted == true)
            {
                SetupActivityIndicator.IsRunning = true;
                SetupActivityIndicator.IsVisible = true;
                SetupProgressCaption.IsVisible = true;
                _setupTask = InitializeInBackgroundAsync(StoreNameEntry.Text?.Trim() ?? string.Empty);
            }
            await (_setupTask ?? throw new InvalidOperationException("راه‌اندازی سرویس کندو شروع نشده است."));
            AdvanceToStep3();
        }
        catch (Exception exception) when (IsExpected(exception) || exception is UnauthorizedAccessException)
        {
            // PO-12: no HTTP codes, token names or English text on the screen; the detail stays in
            // the copied report.
            _lastError = exception.Message;
            ShowStatus("راه‌اندازی خودکار کامل نشد. دوباره «تأیید کد» را بزنید یا «کپی گزارش خطا» را بفرستید.", isError: true);
            CopyReportButton.IsVisible = true;
            SetStep(2);
        }
        finally
        {
            VerifyCodeButton.IsEnabled = true;
            ResendCodeButton.IsEnabled = true;
            FillDemoCodeButton.IsEnabled = true;
            ShowButtonEnabledVisual(VerifyCodeButton, isWizardPrimary: true);
            ShowButtonEnabledVisual(ResendCodeButton, isWizardPrimary: false);
            ShowButtonEnabledVisual(FillDemoCodeButton, isWizardPrimary: false);
        }
    }

    private async Task InitializeInBackgroundAsync(string storeName)
    {
        try
        {
            await ConfigureShopAsync(storeName);
        }
        finally
        {
            SetupActivityIndicator.IsRunning = false;
            SetupActivityIndicator.IsVisible = false;
            SetupProgressCaption.IsVisible = false;
        }
    }

    private async Task ConfigureShopAsync(string storeName)
    {
        // C-95: Stop the Hub started by a previous run of this setup, if any.
        StopPreviousHub();

        // BaseAddress cannot be changed after an HttpClient has sent a request.
        // Each retry starts a new Hub on a new port, so it needs a fresh client.
        _http.Dispose();
        _http = new HttpClient();

        // C-95 + HOTFIX-1: Locate Hub.exe using HubLocator (install layout: ..\hub\,
        // dev layout: .\hub\). Error lists every path checked.
        var appDir = Path.GetDirectoryName(Environment.ProcessPath) ?? string.Empty;
        var hubExe = HubLocator.ResolveHubExe(appDir);
        // HOTFIX-1: the Hub must start in its OWN folder ({install}\hub or .\hub), not the app
        // folder. Deriving it from the resolved exe keeps both layouts correct.
        var hubDir = Path.GetDirectoryName(hubExe) ?? appDir;

        // Installer provisioning records the owner's chosen data folder in HKLM.
        // Without an installed configuration, use the same per-user default as the kit.
        // Refuse to silently abandon the pre-provisioning database if one exists.
        var dataDirectory = GetHubDataDirectory();
        // The supervisor derives the SQLite connection string from this same data folder. Passing
        // the configured folder tells the legacy-database guard that this IS the owner's shop.
        SetupHubDataPath.Resolve(dataDirectory, hubDir, configuredDataDirectory: dataDirectory);
        Directory.CreateDirectory(dataDirectory);

        // C-95: Generate OwnerBootstrapProof so the First-Run Setup can configure
        // owner bootstrap without editing JSON or using PowerShell.
        // Reuse the proof an earlier attempt saved: the running Hub keeps the proof from its own
        // start environment, so minting a new one per attempt makes every retry fail 403.
        var bootstrapProof = HubConnectionResolver.LoadBootstrapProof() ?? Guid.NewGuid().ToString("D");

        // M-025 item 2: ONE fixed local port (with a short ordered fallback) through the shared
        // supervisor, so setup and every later app launch start the SAME Hub on the SAME address.
        // The old code picked an ephemeral port here and started a private Hub process, which is
        // why the saved URL went stale the moment a later launch read it.
        try
        {
            HubConnectionResolver.SaveBootstrapProof(bootstrapProof);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Setup still works; only a later restart would lose owner bootstrap.
            _lastError = exception.Message;
        }

        var supervisor = new HubSupervisor(
            resolveHubExe: () => hubExe,
            resolveDataRoot: () => dataDirectory);
        // The Hub must run with THIS proof; an adopted Hub may carry an older one or none at all.
        _hubBaseUrl = supervisor.EnsureStartedWithCurrentProof(waitTimeout: TimeSpan.FromSeconds(30));
        if (_hubBaseUrl is null)
        {
            // Technical detail is for diagnostics only; keep the storefront message friendly.
            AppCrashReports.LogNote("SetupWizard", "Hub startup failed: " + (supervisor.LastError ?? "no diagnostic detail"));
            throw new InvalidOperationException(
                "سرویس کندو در زمان راه‌اندازی در دسترس نشد. دوباره تلاش کنید.");
        }

        _hubProcess = supervisor;
        _http.BaseAddress = new Uri(_hubBaseUrl + "/");

        // C-87: Create a store ID for this shop and issue an owner session.
        // M-005 item 3c: the endpoint reads HubDeviceId/OwnerUserId/BootstrapProof
        // from the request body (NOT from the Authorization header). Send the
        // full OwnerSessionRequest shape, matching the HubApiClient.Owner test
        // helper and the OwnerSessionRequest contract.
        var storeId = Guid.NewGuid();
        var hubDeviceId = Guid.NewGuid();
        var ownerUserId = Guid.NewGuid();


        var ownerSessionBody = new
        {
            hub_device_id = hubDeviceId,
            owner_user_id = ownerUserId,
            bootstrap_proof = bootstrapProof
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/v1/stores/{storeId}/owner-sessions");
        request.Content = new StringContent(
            JsonSerializer.Serialize(ownerSessionBody),
            Encoding.UTF8,
            "application/json");

        using var response = await _http.SendAsync(request);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync();
            // The technical detail (HTTP code and body) reaches only the copied report.
            throw new InvalidOperationException($"نشست مالک ایجاد نشد (HTTP {(int)response.StatusCode}): {body}");
        }

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;

        var sessionToken = root.TryGetProperty("session_token", out var tokenProp)
            ? tokenProp.GetString() ?? string.Empty
            : string.Empty;

        if (string.IsNullOrWhiteSpace(sessionToken))
        {
            throw new InvalidOperationException("نشست مالک issuing نشد: session_token در پاسخ موجود نیست.");
        }

        // C-95: Save profile, session token, and Hub base URL so the app can
        // connect to the Hub this setup started.
        _shopProfile = new LocalUserProfile(AppUserRole.Store);
        _pendingToken = new DeviceTokenRecord(sessionToken, storeId);
    }

    private async void OnFinishClicked(object? sender, EventArgs e)
    {
        if (_pendingToken is null || _hubBaseUrl is null) return;
        try
        {
            var schedule = BackupWeeklyRadioButton.IsChecked ? "weekly"
                : BackupDailyRadioButton.IsChecked ? "daily"
                : null;
            var configuration = SetupConfiguration.Create(StoreNameEntry.Text, ManagerNameEntry.Text,
                ManagerPhoneEntry.Text, _backupDirectoryValue, schedule);
            _configurationStore.Save(configuration);
            _tokenFile.Save(_pendingToken);
            SaveHubBaseUrl(_hubBaseUrl);
            _profiles.Save(_shopProfile!);

            // Transfer the exact supervisor that started the Hub with this setup's bootstrap
            // proof. The app watchdog must own this same process, not start a second proofless Hub.
            if (_hubProcess is null)
                throw new InvalidOperationException("سرویس راه‌اندازی فروشگاه آماده نیست.");
            HubRuntime.Adopt(_hubProcess);
            _hubProcess = null;
        }
        catch (Exception exception) when (IsExpected(exception) || exception is UnauthorizedAccessException)
        {
            _lastError = exception.Message;
            ShowStatus("ذخیره تنظیمات ناموفق بود. «کپی گزارش خطا» را بزنید.", isError: true);
            CopyReportButton.IsVisible = true;
            return;
        }
        await Task.Delay(200);
#if WINDOWS
        // C-DESIGN: leave the fixed Setup chrome behind — main window is 1280 x 800, resizable.
        Kandoo.App.WinUI.WindowChrome.ApplyMainChrome();
#endif
        // PM 2026-12-05 finding (الف): do NOT pass the Persian window title here — it overwrote
        // the pinned ASCII «Kandoo» caption on the Main window (owner order 2026-12-03: the
        // Persian caption rendered as «?» in the Win11 taskbar hover preview) and read as a
        // duplicate shell title next to the platform back chevron. The caption stays «Kandoo»;
        // the in-app brand text lives inside the pages.
        Application.Current!.MainPage = KandooNavigation.Create(new MainPage(_shopProfile ?? new LocalUserProfile(AppUserRole.Store), _profiles));
    }

    private async void OnCopyReportClicked(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_lastError))
            return;

        try
        {
            await Clipboard.Default.SetTextAsync(_lastError);
            CopyStatusLabel.Text = "گزارش کپی شد.";
        }
        catch (Exception)
        {
            CopyStatusLabel.Text = HubServiceMessages.CopyReportFailed;
        }
    }

    /// <summary>Called when the app closes while Setup is still in progress.</summary>
    public void StopHubIfNotAdopted() => StopPreviousHub();

    /// <summary>Stops the Hub started by a previous attempt of this setup, if any.</summary>
    private void StopPreviousHub()
    {
        try
        {
            _hubProcess?.Stop();
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            // Best-effort stop; if the process is already gone, that is fine.
        }

        _hubProcess = null;
    }

    private static string GetHubDataDirectory()
    {
#if WINDOWS
        // The installer is 64-bit and stores this path in the 64-bit registry view.
        using var root = Microsoft.Win32.RegistryKey.OpenBaseKey(
            Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryView.Registry64);
        using var key = root.OpenSubKey(@"SOFTWARE\Kandoo", writable: false);
        if (key is not null)
        {
            var configured = key.GetValue("DataDirectory") as string;
            if (string.IsNullOrWhiteSpace(configured))
                throw new InvalidOperationException("مسیر داده نصب‌شده معتبر نیست؛ برای جلوگیری از ایجاد فروشگاه خالی، نصب را بررسی کنید.");
            return configured;
        }
#endif
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Kandoo");
    }

    /// <summary>Persists the chosen Hub base URL so Kandoo.App can read it.</summary>
    private static void SaveHubBaseUrl(string hubBaseUrl)
    {
        var folder = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "kandoo.hub-url.v1.txt");
        File.WriteAllText(path, hubBaseUrl);
    }

    private static bool IsExpected(Exception exception) => exception is ArgumentException or
        FormatException or InvalidOperationException or IOException or HttpRequestException or
        TaskCanceledException or Win32Exception or SocketException or JsonException or NotSupportedException or
        System.Security.SecurityException;
}
