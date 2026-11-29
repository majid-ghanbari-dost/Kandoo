using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Internals;

namespace Kandoo.App;

public partial class App : Application
{
    public App()
    {
        InitializeComponent();
        IUserProfileStore profiles = new PreferencesUserProfileStore();
        var profile = profiles.Load();
        // C-92 role switch: the remembered role decides the home screen
        // (customer mode lands on فاکتورهای من; store/both on the store workspace).
        Page startPage = profile is null
            ? new SetupWizardPage(profiles)
            : RoleStartPages.HomeFor(profile, profiles);
        MainPage = new NavigationPage(startPage);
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
        // Setup wizard: fixed 760 x 820, not resizable, not maximizable, centered
        // Main app: default 1280 x 800, minimum 1100 x 720
        if (MainPage is NavigationPage navPage && navPage.RootPage is SetupWizardPage)
        {
            window.Width = 760;
            window.Height = 820;
            window.MinimumWidth = 760;
            window.MinimumHeight = 820;
            window.MaximumWidth = 760;
            window.MaximumHeight = 820;
            // NOTE: Window.IsMaximizable only exists in newer MAUI than net8 (MAUI 10), so the
            // non-maximizable constraint for the Setup window is enforced in the Windows-only
            // lifecycle hook via OverlappedPresenter.IsMaximizable (Platforms/Windows/WindowChrome.cs).
            window.Title = "راه‌اندازی اولیه - فاکتور دیجیتال کندو";
        }
        else
        {
            window.Width = 1280;
            window.Height = 800;
            window.MinimumWidth = 1100;
            window.MinimumHeight = 720;
            window.Title = "فاکتور دیجیتال کندو";
        }
        
        // Title bar colors are configured by the Windows-only lifecycle hook in
        // MauiProgram/Platforms/Windows/WindowChrome.cs (UI-QUALITY-SPEC §1).
        return window;
    }
}
