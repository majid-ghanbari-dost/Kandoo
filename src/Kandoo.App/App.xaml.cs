using Kandoo.App.Logic;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Internals;

namespace Kandoo.App;

public partial class App : Application
{
    // Stage-2 PO 2026-12-01 §4: default LIGHT on first install, the user's choice
    // persisted (kandoo.theme.v1) and re-applied on every launch. KANDOO_THEME wins
    // for the CI/screenshot harness only. Light is never imposed on a dark preference.
    public App()
    {
        UserAppTheme = KandooTheme.ResolveStartup();

        // M-025 item 2: the Hub now starts WITH the app. Before this call existed only the
        // First-Run Setup wizard and --self-check started a Hub, so after a close/reopen (or a
        // reboot) every screen talked to a saved URL whose process was long gone: the owner saw
        // "actively refused it (localhost:49545)". EnsureStarted() is bounded and never throws;
        // when it fails the pages show the shared "سرویس کندو در دسترس نیست" card and the
        // watchdog keeps retrying, instead of the app dying on startup.
        HubRuntime.EnsureStarted();
        HubRuntime.StartWatchdog();
        // DEF-10: a renewed Hub session is written to the same diagnostics log the owner's error report
        // comes from, so "my groups disappeared" can be answered from the log next time.
        HubSessionRenewalHandler.NoteSink = message => AppCrashReports.LogNote("HubSession", message);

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
        else if (ScreenAuditPlan.IsCaptureRequested())
        {
            // M-027 §1 (C-HOLOO with C-PLAT): the screenshot job must open ONE named screen, otherwise
            // it can only ever capture the launch frame. KANDOO_SCREEN names the screen; an unknown name
            // falls back to the normal start rather than capturing the wrong page under the right file.
            //
            // The profile is supplied by the harness when none is stored: Preferences on Windows keeps
            // the role in a place a CI script cannot portably write, and asking the capture job to fake
            // it would make the run depend on an implementation detail. A store profile is what a
            // Windows install has (AppRolePolicy supports Store only), so nothing untrue is shown.
            var auditProfile = profile ?? new LocalUserProfile(AppUserRole.Store);
            startPage = ScreenAuditLauncher.Create(
                Environment.GetEnvironmentVariable(ScreenAuditPlan.ScreenVariable), auditProfile, profiles)
                ?? RoleStartPages.HomeFor(auditProfile, profiles);
        }
        else
        {
            // C-92 role switch: the remembered role decides the home screen
            // (customer mode lands on فاکتورهای من; store/both on the store workspace).
            startPage = profile is null
                ? new SetupWizardPage(profiles)
                : RoleStartPages.HomeFor(profile, profiles);
        }
        // The NavigationPage bar sits below the Windows custom title bar. Roots carry no
        // back affordance and the platform bar renders the page title with system-default
        // colors (near-black), which is unreadable on the dark page when the app forces a
        // theme opposite to the OS — so KandooNavigation hides the bar on the root and
        // themes the bar that remains for pushed pages. (Real-install evidence, PR #123.)
        MainPage = KandooNavigation.Create(startPage);

        // M-027 §1 "every page scrolled to its end": a second state of the SAME screen. The scroll is
        // queued on the page's own dispatcher because a ScrollView does not know its content height
        // until it has been laid out; the harness waits for the page to settle before capturing.
        if (ScreenAuditPlan.IsCaptureRequested() && ScreenAuditPlan.IsEndScrollRequested())
        {
            startPage.Dispatcher.Dispatch(async () =>
            {
                await Task.Delay(600);
                if (!ScreenAuditLauncher.ScrollToEnd(startPage))
                {
                    // Technical note for the run log; the capture still happens (a short page has
                    // nothing to scroll, and saying so is better than a silently duplicated frame).
                    System.Diagnostics.Debug.WriteLine("ScreenAudit: page has no ScrollView; end state not applicable");
                }
            });
        }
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
        // than 960 x 800), minimum 800 x 600; main 1280 x 800, minimum 1024 x 720
        // (Stage-2 final closure order). Both maximizable. Frame size/position persist across runs
        // (kandoo.window.frame) but the restore is always clamped back into the current
        // monitor work area by WindowChrome, so an off-screen restore is impossible and the
        // window never renders below the work area even at 100% DPI on 1024-wide screens.
        // Owner order (empty-state/taskbar defect round, 2026-12-03): the SHELL identity is
        // pinned to the ASCII name "Kandoo". The Persian window caption reached the Win11
        // taskbar hover preview as "?", so the title bar caption, the taskbar group label and
        // the hover/ALT-TAB preview must all read exactly "Kandoo". The in-app Persian
        // identity (KandooTopBar heading, page content) is unaffected — only the window
        // caption is pinned here and in WindowChrome.ApplyMainChrome / Kandoo.App.csproj.
        if (MainPage is NavigationPage navPage && navPage.RootPage is SetupWizardPage)
        {
            window.Width = 880;
            window.Height = 720;
            window.MinimumWidth = 800;
            window.MinimumHeight = 600;
        }
        else
        {
            window.Width = 1280;
            window.Height = 800;
            window.MinimumWidth = 1024;
            window.MinimumHeight = 720;
        }

        // DEF (Win11 taskbar preview shows "?"): the shell-facing window title was the
        // Persian string "فاکتور دیجیتال کندو", which the Windows 11 taskbar hover preview
        // could not render and displayed as a question mark. The shell name is now pinned
        // to the fixed, pure-ASCII English brand name "Kandoo" so the window title bar,
        // the taskbar button label and the floating preview all show one consistent name.
        // Persian stays untouched inside the pages (ContentPage titles / navigation bar).
        window.Title = "Kandoo";

        // M-025 item 2: stop the Hub this app started when the window closes, so a closed app
        // leaves no orphaned Kandoo.Hub.exe holding the fixed port. The next launch starts it
        // again (and adopts a survivor if this event never fired, e.g. the process was killed).
        window.Destroying += static (_, _) => HubRuntime.Stop();

        // DEF-01 (round 8): caption buttons are the OS-standard, always-visible ones.
        // The Windows-only lifecycle hook in MauiProgram/Platforms/Windows/WindowChrome.cs
        // owns icon + work-area placement; it no longer overrides caption button colors.
        return window;
    }
}
