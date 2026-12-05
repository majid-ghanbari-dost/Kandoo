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
        else if (string.Equals(Environment.GetEnvironmentVariable("KANDOO_START_PAGE"), "dashboard", StringComparison.OrdinalIgnoreCase))
        {
            // CI screenshot harness (owner round 8, DEF-04/DEF-06): boots straight into the store
            // dashboard so its real light+dark frames can be captured on a machine that has never
            // completed setup. Harness-only, exactly like KANDOO_FORCE_SETUP; unset = normal start.
            startPage = new MainPage(profile ?? new LocalUserProfile(AppUserRole.Store), profiles);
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

        // Set window size based on the starting page
        // Setup wizard: about 960 x 800, minimum 800 x 700, resizable, centered (M-016 §2)
        // Main app: default 1280 x 800, minimum 1100 x 720
        if (MainPage is NavigationPage navPage && navPage.RootPage is SetupWizardPage)
        {
            window.Width = 960;
            window.Height = 800;
            window.MinimumWidth = 800;
            window.MinimumHeight = 700;
        }
        else
        {
            window.Width = 1280;
            window.Height = 800;
            window.MinimumWidth = 1100;
            window.MinimumHeight = 720;
        }

        // DEF (Win11 taskbar preview shows "?"): the shell-facing window title was the
        // Persian string "فاکتور دیجیتال کندو", which the Windows 11 taskbar hover preview
        // could not render and displayed as a question mark. The shell name is now pinned
        // to the fixed, pure-ASCII English brand name "Kandoo" so the window title bar,
        // the taskbar button label and the floating preview all show one consistent name.
        // Persian stays untouched inside the pages (ContentPage titles / navigation bar).
        window.Title = "Kandoo";

        // Title bar colors are configured by the Windows-only lifecycle hook in
        // MauiProgram/Platforms/Windows/WindowChrome.cs (UI-QUALITY-SPEC §1).
        return window;
    }
}
