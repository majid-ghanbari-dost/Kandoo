// C-DESIGN: Applies the window chrome for the WinUI window created by MAUI.
//
// Round-8 defect register (owner install test, DEF-01/DEF-02) — what this file now does:
//   DEF-01 (BLOCKER): the OS renders the standard caption buttons (minimize / maximize /
//     close). The ink/cream caption-button color overrides from the first rebuild are gone —
//     the owner's machine showed NO caption buttons at all, and DEF-01 orders standard
//     always-visible buttons with standard hit-testing. Deviation from UI-QUALITY-SPEC §1
//     (ink title bar band) is OWNER-ORDERED and marked for the PM. The title bar is the
//     system default; caption buttons keep OS placement (right side), which is the correct
//     side for LTR chrome; the RTL leak into chrome stays blocked by the LTR window
//     FlowDirection in App.xaml.cs.
//   DEF-02 (BLOCKER): the app window ALWAYS fits the current monitor work area, clamped and
//     centered on every launch — it can no longer open with the title bar (and therefore the
//     caption buttons) above the visible desktop edge. Sizes are device-independent units and
//     the process is PerMonitorV2 DPI aware (app.manifest), so rendering is identical at
//     100/125/150% scaling. Maximizing is standard (OverlappedPresenter). No bounds are saved
//     across launches, so a previously off-screen position cannot persist.
// Setup window: 880 x 720 DIPs (owner: "کمی عرضش کمتر" — somewhat narrower than the ill-
//   proportioned 960 x 800), minimum 800 x 600, resizable, maximizable, centered.
// Main window: default 1280 x 800 DIPs, minimum 1100 x 720 DIPs, maximizable, centered.
//
// NOTE: everything is fully qualified — MAUI's implicit usings (Microsoft.Maui.Graphics.Color,
// Microsoft.Maui.Controls.Window) collide with Windows.UI.Color / Microsoft.UI.Xaml.Window.

using WinUIWindow = Microsoft.UI.Xaml.Window;

namespace Kandoo.App.WinUI;

internal static class WindowChrome
{
    private static WinUIWindow? _current;
    private static int _desiredWidthDip = 1280;
    private static int _desiredHeightDip = 800;

    // Setup: 880 x 720 (owner DEF-02: somewhat narrower than the old 960 x 800).
    public const int SetupWidthDip = 880;
    public const int SetupHeightDip = 720;
    // Main dashboard.
    public const int MainWidthDip = 1280;
    public const int MainHeightDip = 800;

    public static void Configure(WinUIWindow window, bool isSetup)
    {
        if (window is null)
        {
            return;
        }

        _current = window;
        _desiredWidthDip = isSetup ? SetupWidthDip : MainWidthDip;
        _desiredHeightDip = isSetup ? SetupHeightDip : MainHeightDip;

        // C-DESIGN: the brand logo is the window icon (spec §1). kandoo.ico is copied next to
        // the exe by the csproj; guard with File.Exists so a missing file never breaks window
        // creation.
        System.IntPtr hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
        Microsoft.UI.WindowId windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hwnd);
        Microsoft.UI.Windowing.AppWindow? appWindow =
            Microsoft.UI.Windowing.AppWindow.GetFromWindowId(windowId);
        if (appWindow is null)
        {
            return;
        }

        string iconPath = System.IO.Path.Combine(System.AppContext.BaseDirectory, "kandoo.ico");
        if (System.IO.File.Exists(iconPath))
        {
            try
            {
                appWindow.SetIcon(iconPath);
            }
            catch
            {
                // Best effort: the exe icon (ApplicationIcon) still applies.
            }
        }

        if (appWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter)
        {
            presenter.IsResizable = true;
            presenter.IsMaximizable = true;
            presenter.IsMinimizable = true;
        }

        Place(appWindow, windowId, window);
    }

    /// <summary>Switches the window from the Setup chrome to the main-app chrome and
    /// re-places it in the work area (called when the wizard finishes). No-op if the
    /// lifecycle hook never ran.</summary>
    public static void ApplyMainChrome()
    {
        WinUIWindow? window = _current;
        if (window is null)
        {
            return;
        }

        _desiredWidthDip = MainWidthDip;
        _desiredHeightDip = MainHeightDip;

        System.IntPtr hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
        Microsoft.UI.WindowId windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hwnd);
        Microsoft.UI.Windowing.AppWindow? appWindow =
            Microsoft.UI.Windowing.AppWindow.GetFromWindowId(windowId);
        if (appWindow is null)
        {
            return;
        }

        if (appWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter)
        {
            presenter.IsResizable = true;
            presenter.IsMaximizable = true;
            presenter.IsMinimizable = true;
        }

        Place(appWindow, windowId, window);
    }

    /// <summary>Clamps the window to the current monitor work area (with a margin) and centers
    /// it, in physical pixels. Runs on every launch and on the setup→main swap, so the window
    /// can never be created with its caption row above the visible desktop edge (DEF-02).</summary>
    private static void Place(
        Microsoft.UI.Windowing.AppWindow appWindow,
        Microsoft.UI.WindowId windowId,
        WinUIWindow window)
    {
        Microsoft.UI.Windowing.DisplayArea? displayArea = Microsoft.UI.Windowing.DisplayArea.GetFromWindowId(
            windowId,
            Microsoft.UI.Windowing.DisplayAreaFallback.Primary);
        if (displayArea is null)
        {
            return;
        }

        Windows.Graphics.RectInt32 workArea = displayArea.WorkArea;
        const int margin = 32; // physical px breathing room around the frame

        // Scale (DIPs -> physical pixels) for the current display. Prefer the XamlRoot
        // rasterization scale; fall back to the ratio between the physical frame MAUI produced
        // and the DIPs we asked CreateWindow for; last resort 1.0 (100% scaling).
        double scale = 1.0;
        try
        {
            Microsoft.UI.Xaml.FrameworkElement? content = window.Content as Microsoft.UI.Xaml.FrameworkElement;
            double xamlScale = content?.XamlRoot?.RasterizationScale ?? 0.0;
            if (xamlScale > 0.5)
            {
                scale = xamlScale;
            }
            else if (_desiredWidthDip > 0 && appWindow.Size.Width > 0)
            {
                scale = System.Math.Max(1.0, System.Math.Min(4.0, (double)appWindow.Size.Width / _desiredWidthDip));
            }
        }
        catch
        {
            scale = 1.0;
        }

        int desiredWidth = (int)System.Math.Round(_desiredWidthDip * scale);
        int desiredHeight = (int)System.Math.Round(_desiredHeightDip * scale);

        int width = System.Math.Max(320, System.Math.Min(desiredWidth, workArea.Width - (2 * margin)));
        int height = System.Math.Max(240, System.Math.Min(desiredHeight, workArea.Height - (2 * margin)));

        appWindow.Resize(new Windows.Graphics.SizeInt32(width, height));

        int x = workArea.X + ((workArea.Width - width) / 2);
        int y = workArea.Y + ((workArea.Height - height) / 2);
        appWindow.Move(new Windows.Graphics.PointInt32(x, y));
    }
}
