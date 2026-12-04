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
    private Process? _hubProcess;
    private string? _hubBaseUrl;
    private LocalUserProfile? _shopProfile;
    private DeviceTokenRecord? _pendingToken;
    private Task? _setupTask;

    // DEF-05 (owner img 13): the intended selection of the backup-schedule dropdown.
    // Hydrated from the saved setup preference (or the «روزانه» default), mirrored from
    // the user's picks, and re-asserted whenever the native control may have lost it.
    private int _backupScheduleIndex;
    private readonly SetupDemoVerification _verification = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "outbox"));

    // C-95: Hub port is chosen dynamically per run (free localhost port)
    // so this run never conflicts with a Hub from a previous run.

    public SetupWizardPage(IUserProfileStore profiles)
    {
        _profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
        // _http.BaseAddress is set dynamically in ConfigureShopAsync after a
        // free port is chosen for this run.
        InitializeComponent();
        BackupPathEntry.Text = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Kandoo", "backups");

        // DEF-05 (owner img 13): entering the backup step must show a value inside the
        // dropdown — the last saved choice, or «روزانه» when nothing is saved yet. The
        // constructor alone is not enough: on Windows the WinUI ComboBox resets its
        // selection when the MAUI handler assigns ItemsSource at attach time, so the
        // selection is re-asserted on Loaded and on every step-3 entry (see
        // ApplyBackupScheduleSelection) and the box never renders empty.
        _backupScheduleIndex = BackupScheduleOptions.ResolveIndex(_configurationStore.Load()?.BackupSchedule);
        BackupSchedulePicker.SelectedIndexChanged += OnBackupScheduleIndexChanged;
        BackupSchedulePicker.Loaded += OnBackupSchedulePickerLoaded;
        ApplyBackupScheduleSelection();

        // Board (Setup.dc.html): inputs get a 1 px #C9B88E border that becomes 2 px honey while focused.
        WireFieldFocus(StoreNameEntry, StoreNameBorder);
        WireFieldFocus(ManagerNameEntry, ManagerNameBorder);
        WireFieldFocus(ManagerPhoneEntry, ManagerPhoneBorder);
        WireFieldFocus(DemoCodeEntry, DemoCodeBorder);
        WireFieldFocus(BackupPathEntry, BackupPathBorder);

        SetStep(1);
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
    private static readonly Color DarkBorderColor = Color.FromArgb("#4A3E31");
    private static readonly Color DarkReviewColor = Color.FromArgb("#F19B6C");
    private static readonly Color LightBorderStrongColor = Color.FromArgb("#C9B88E");
    private static readonly Color ReviewLightColor = Color.FromArgb("#9A3B0A");
    private static readonly Color MutedDeepLightColor = Color.FromArgb("#5A4630");

    private static bool IsDark => Application.Current?.RequestedTheme == AppTheme.Dark;
    private static Color ThemedUpcomingCircle => IsDark ? DarkWaxColor : WaxColor;
    private static Color ThemedUpcomingText => IsDark ? DarkMutedColor : MutedColor;
    private static Color ThemedBodyText => IsDark ? DarkTextColor : InkColor;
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
                captions[i].TextColor = ThemedBodyText;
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
                captions[i].TextColor = ThemedUpcomingText;
                captions[i].FontFamily = "Vazirmatn";
            }
        }
    }

    private void ShowStatus(string message, bool isError = false)
    {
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
        ApplyBackupScheduleSelection();
        ShowStatus("مرحله ۳: مسیر و برنامه پشتیبان را انتخاب کنید.");
    }

    private void OnBackupScheduleIndexChanged(object? sender, EventArgs e)
    {
        // A successful selection — the user's pick from the open menu or a programmatic
        // restore — becomes the new intent. The native reset that Windows pushes as -1
        // is ignored so a later re-assert can restore the visible value.
        if (BackupSchedulePicker.SelectedIndex >= 0)
            _backupScheduleIndex = BackupSchedulePicker.SelectedIndex;
    }

    private void OnBackupSchedulePickerLoaded(object? sender, EventArgs e) =>
        ApplyBackupScheduleSelection();

    /// <summary>
    /// Root-cause UI fix for DEF-05 (owner img 13): the WinUI ComboBox clears its
    /// selection when the MAUI handler assigns ItemsSource on attach, which erased the
    /// constructor-time SelectedIndex and shipped an empty dropdown in both themes.
    /// Re-applying the intended index once the native control is live (Loaded) and
    /// whenever step 3 becomes visible keeps «روزانه»/«هفتگی» on screen, keeps the
    /// chosen text inside the closed box, and re-shows the saved choice on re-entry.
    /// </summary>
    private void ApplyBackupScheduleSelection()
    {
        if (BackupSchedulePicker.SelectedIndex != _backupScheduleIndex)
            BackupSchedulePicker.SelectedIndex = _backupScheduleIndex;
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
            _lastError = exception.Message;
            ShowStatus("کد نمایشی در صندوق خروجی نوشته نشد: " + exception.Message, isError: true);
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
            ShowStatus("نوشتن کد نمایشی ناموفق بود: " + exception.Message, isError: true);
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
            ShowStatus("کد نمایشی پذیرفته شد؛ در انتظار راه‌اندازی هاب…");
            await (_setupTask ?? throw new InvalidOperationException("راه‌اندازی هاب شروع نشده است."));
            AdvanceToStep3();
        }
        catch (Exception exception) when (IsExpected(exception) || exception is UnauthorizedAccessException)
        {
            _lastError = exception.Message;
            ShowStatus("خطا در راه‌اندازی خودکار: " + exception.Message, isError: true);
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
        var databasePath = SetupHubDataPath.Resolve(dataDirectory, hubDir);
        Directory.CreateDirectory(dataDirectory);

        // C-95: Generate OwnerBootstrapProof so the First-Run Setup can configure
        // owner bootstrap without editing JSON or using PowerShell.
        var bootstrapProof = Guid.NewGuid().ToString("D");

        // C-95: Pick a free random localhost port so this run never binds to a
        // port already held by a Hub from an earlier click/test with a
        // different proof.
        var hubPort = GetFreePort();
        _hubBaseUrl = $"http://localhost:{hubPort}";
        _http.BaseAddress = new Uri(_hubBaseUrl + "/");

        // C-95: Start Hub.exe as a background process with OwnerBootstrapProof
        // passed via environment variable and ASPNETCORE_URLS on the chosen port.
        var startInfo = new ProcessStartInfo
        {
            FileName = hubExe,
            WorkingDirectory = hubDir,
            UseShellExecute = false,
            CreateNoWindow = true,
            // Undrained redirected pipes can fill and block the Hub.
            RedirectStandardOutput = false,
            RedirectStandardError = false,
        };
        startInfo.EnvironmentVariables["ConnectionStrings__HubSqlite"] = SetupHubDataPath.ConnectionString(databasePath);
        startInfo.EnvironmentVariables["Hub__OwnerBootstrapProof"] = bootstrapProof;
        startInfo.EnvironmentVariables["ASPNETCORE_URLS"] = _hubBaseUrl;

        _hubProcess = Process.Start(startInfo);
        if (_hubProcess is null)
        {
            throw new InvalidOperationException("نمی‌توان Kandoo.Hub.exe را راه‌اندازی کرد.");
        }

        // C-95: Wait for Hub to become available on the chosen port.

        await WaitForHubAsync(TimeSpan.FromSeconds(30));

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
            var schedule = BackupSchedulePicker.SelectedIndex switch
            {
                0 => BackupScheduleOptions.Daily,
                1 => BackupScheduleOptions.Weekly,
                _ => null
            };
            var configuration = SetupConfiguration.Create(StoreNameEntry.Text, ManagerNameEntry.Text,
                ManagerPhoneEntry.Text, BackupPathEntry.Text, schedule);
            _configurationStore.Save(configuration);
            _tokenFile.Save(_pendingToken);
            SaveHubBaseUrl(_hubBaseUrl);
            _profiles.Save(_shopProfile!);
        }
        catch (Exception exception) when (IsExpected(exception) || exception is UnauthorizedAccessException)
        {
            _lastError = exception.Message;
            ShowStatus("ذخیره تنظیمات ناموفق بود: " + exception.Message, isError: true);
            CopyReportButton.IsVisible = true;
            return;
        }
        await Task.Delay(200);
#if WINDOWS
        // C-DESIGN: leave the fixed Setup chrome behind — main window is 1280 x 800, resizable.
        Kandoo.App.WinUI.WindowChrome.ApplyMainChrome();
#endif
        Application.Current!.MainPage = new NavigationPage(new MainPage(_shopProfile ?? new LocalUserProfile(AppUserRole.Store), _profiles));
    }

    private async Task WaitForHubAsync(TimeSpan timeout)
    {
        var deadline = DateTimeOffset.UtcNow.Add(timeout);
        while (DateTimeOffset.UtcNow < deadline)
        {
            try
            {
                using var health = await _http.GetAsync("/health");
                if (health.IsSuccessStatusCode)
                {
                    return;
                }
            }
            catch
            {
                // Hub not yet available; keep waiting.
            }
            await Task.Delay(500);
        }
        throw new InvalidOperationException("سرویس هاب در زمان انتظار در دسترس نشد.");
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
        catch (Exception exception)
        {
            CopyStatusLabel.Text = $"کپی ناموفق: {exception.Message}";
        }
    }

    /// <summary>Stops the Hub process started by a previous run of this setup, if any.</summary>
    private void StopPreviousHub()
    {
        if (_hubProcess is not null && !_hubProcess.HasExited)
        {
            try
            {
                _hubProcess.Kill();
                _hubProcess.WaitForExit(5000);
            }
            catch
            {
                // Best-effort kill; if the process is already gone, that is fine.
            }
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

    /// <summary>Returns a free TCP port on localhost.</summary>
    private static int GetFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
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
