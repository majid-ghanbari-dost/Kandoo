using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Internals;

namespace Kandoo.App;

public partial class App : Application
{
    // M-016: screenshot/CI harness hook. KANDOO_THEME=dark|light forces UserAppTheme;
    // unset means "follow the system theme" (MAUI default). No user-facing setting.
    public App()
    {
        var forcedTheme = Environment.GetEnvironmentVariable("KANDOO_THEME");
        if (string.Equals(forcedTheme, "dark", StringComparison.OrdinalIgnoreCase))
        {
            UserAppTheme = AppTheme.Dark;
        }
        else if (string.Equals(forcedTheme, "light", StringComparison.OrdinalIgnoreCase))
        {
            UserAppTheme = AppTheme.Light;
        }

        InitializeComponent();
        IUserProfileStore profiles = new PreferencesUserProfileStore();
        var profile = profiles.Load();
        Page startPage;
        // CI screenshot harness (M-016): KANDOO_FORCE_SETUP=1 always opens the wizard,
        // so the Setup screens can be captured even on a profile that already completed
        // first run. Unset = normal role-based start.
        if (string.Equals(Environment.GetEnvironmentVariable("KANDOO_FORCE_SETUP"), "1", StringComparison.Ordinal))
        {
            startPage = new SetupWizardPage(profiles);
        }
        else
        {
            // C-92 role switch: the remembered role decides the home screen
            // (customer mode lands on فاکتورهای من; store/both on the store workspace).
            startPage = profile is null
                ? new SetupWizardPage(profiles)
                : RoleStartPages.HomeFor(profile, profiles);
        }
        // The NavigationPage bar sits below the Windows custom title bar; theme it so it
        // never shows the platform default (light in dark mode).
        bool dark = UserAppTheme == AppTheme.Dark || (UserAppTheme == AppTheme.Unspecified && RequestedTheme == AppTheme.Dark);
        MainPage = new NavigationPage(startPage)
        {
            BarBackgroundColor = dark ? Color.FromArgb("#2A221C") : Color.FromArgb("#FFF8E7"),
            BarTextColor = dark ? Color.FromArgb("#F4EBDD") : Color.FromArgb("#2B1D0E"),
        };
    }

    // M-005 item 3a: keep window chrome (minimize/close) on the RIGHT on Windows
    // while page content stays RTL (Persian). PageStyle already sets
    // FlowDirection=RightToLeft on ContentPage; that must not leak to the
    // window title bar. Override CreateWindow to force LTR chrome only.
    // C-DESIGN: Set title bar colors and window sizes per UI-QUALITY-SPEC §1
    protected override Window CreateWindow(IActivationState activationState)
    {
        var window = base.CreateWindow(activationState);
        window.FlowDirection = FlowDirection.LeftToRight;
        
        // Set window size based on the starting page (DIPs; the Windows-only lifecycle hook
        // clamps + re-centers to the monitor work area in physical pixels — see WindowChrome).
        // DEF-02 (round 8) + PO 2026-12-01 §2: Setup 880 x 720 (owner: "somewhat narrower"
        // than 960 x 800), minimum 800 x 600; main 1280 x 800, minimum 1100 x 720. Both
        // maximizable. Frame size/position persist across runs (kandoo.window.frame) but the
        // restore is always clamped back into the current monitor work area by WindowChrome,
        // so an off-screen restore is impossible.
        if (MainPage is NavigationPage navPage && navPage.RootPage is SetupWizardPage)
        {
            window.Width = 880;
            window.Height = 720;
            window.MinimumWidth = 800;
            window.MinimumHeight = 600;
            window.Title = "فاکتور دیجیتال کندو — راه‌اندازی اولیه";
        }
        else
        {
            window.Width = 1280;
            window.Height = 800;
            window.MinimumWidth = 1100;
            window.MinimumHeight = 720;
            window.Title = "فاکتور دیجیتال کندو";
        }
        
        // DEF-01 (round 8): caption buttons are the OS-standard, always-visible ones.
        // The Windows-only lifecycle hook in MauiProgram/Platforms/Windows/WindowChrome.cs
        // owns icon + work-area placement; it no longer overrides caption button colors.
        return window;
    }
}
