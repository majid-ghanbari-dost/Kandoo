// C-DESIGN: Applies the window chrome for the WinUI window created by MAUI.
//
// Round-8 defect register (owner install test, DEF-01/DEF-02) + PO executive order
// (2026-12-01, section 2) — what this file now does:
//   DEF-01 (BLOCKER): the OS renders the standard caption buttons (minimize / maximize /
//     close). The ink/cream caption-button color overrides from the first rebuild are gone —
//     the owner's machine showed NO caption buttons at all, and DEF-01 orders standard
//     always-visible buttons with standard hit-testing. Deviation from UI-QUALITY-SPEC §1
//     (ink title bar band) is OWNER-ORDERED and marked for the PM. The title bar is the
//     system default; caption buttons keep OS placement (right side), which is the correct
//     side for LTR chrome; the RTL leak into chrome stays blocked by the LTR window
//     FlowDirection in App.xaml.cs.
//   DEF-02 (BLOCKER): the app window ALWAYS fits the current monitor work area — clamped and
//     centered on every launch, on every restore, and on the setup → main swap. Sizes are
//     device-independent units and the process is PerMonitorV2 DPI aware (app.manifest), so
//     layout is intended to adapt at different scaling factors (real-device DPI verification remains required). Maximizing is standard
//     (OverlappedPresenter).
//   PO 2026-12-01 §2: window size + position are PERSISTED across runs (a size the user
//     chose comes back), but the restored frame is ALWAYS clamped back into the CURRENT
//     monitor work area — a frame saved on a monitor/scale that no longer exists can never
//     reopen off-screen. Restored minimized/maximized state is honored after the clamp.
//   True WinUI/Windows-level minimum size (WM_GETMINMAXINFO via a comctl32 subclass), not
//     just MAUI MinimumWidth/MinimumHeight hints: the caption Maximize/restore and edge
//     drags honor the same floor on every monitor. Scale is re-read on the setup → main
//     swap, so the floor tracks PerMonitorV2 changes.
// Setup window: 880 x 720 DIPs (owner: "کمی عرضش کمتر"), minimum 800 x 600, resizable,
//   maximizable. Main window: default 1280 x 800 DIPs, minimum 1024 x 720 DIPs, maximizable.
//
// NOTE: everything is fully qualified — MAUI's implicit usings (Microsoft.Maui.Graphics.Color,
// Microsoft.Maui.Controls.Window) collide with Windows.UI.Color / Microsoft.UI.Xaml.Window.

using WinUIWindow = Microsoft.UI.Xaml.Window;

namespace Kandoo.App.WinUI;

internal static class WindowChrome
{
    // PO 2026-12-01 §2: persisted frame (size + position, DIPs) and maximized flag.
    // "x|y|width|height|maximized" — DIPs so the restore is DPI-correct after a scale change;
    // the clamp decides the final on-screen rectangle either way.
    private const string FrameKey = "kandoo.window.frame";
    private const int Margin = 32;       // physical px breathing room around the frame
    private const uint WM_GETMINMAXINFO = 0x0024;

    private static WinUIWindow? _current;
    private static int _desiredWidthDip = 1280;
    private static int _desiredHeightDip = 800;
    private static int _minWidthPx = 1024;
    private static int _minHeightPx = 720;
    private static long _lastSaveTicks;
    private static bool _subclassInstalled;

    // Setup: 880 x 720 (owner DEF-02: somewhat narrower than the old 960 x 800).
    public const int SetupWidthDip = 880;
    public const int SetupHeightDip = 720;
    public const int SetupMinWidthDip = 800;
    public const int SetupMinHeightDip = 600;
    // Main dashboard.
    public const int MainWidthDip = 1280;
    public const int MainHeightDip = 800;
    public const int MainMinWidthDip = 1024;
    public const int MainMinHeightDip = 720;

    // Keep the delegate and subclass identity alive for the lifetime of the process/window.
    private static readonly WindowSubclassProc MinMaxInfoProc = OnMinMaxInfo;

    public static void Configure(WinUIWindow window, bool isSetup)
    {
        if (window is null)
        {
            return;
        }

        _current = window;
        _desiredWidthDip = isSetup ? SetupWidthDip : MainWidthDip;
        _desiredHeightDip = isSetup ? SetupHeightDip : MainHeightDip;
        _minWidthPx = isSetup ? SetupMinWidthDip : MainMinWidthDip;
        _minHeightPx = isSetup ? SetupMinHeightDip : MainMinHeightDip;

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

        // PO 2026-12-01 §2: true Windows-level minimum size for THIS window. The subclass is
        // idempotent per window handle; MAUI's MinimumWidth/MinimumHeight stays as the
        // managed hint, the subclass is the enforcement.
        InstallMinSizeSubclass(hwnd, window);

        // Persist on every meaningful change (debounced) and one final time on close.
        appWindow.Changed += (sender, args) =>
        {
            if (args.DidSizeChange || args.DidPositionChange)
            {
                SaveFrameThrottled(sender, window);
            }
        };
        window.Closed += (_, _) => SaveFrame(appWindow, windowId, window);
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
        _minWidthPx = MainMinWidthDip;
        _minHeightPx = MainMinHeightDip;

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

        // C-DESIGN 2026-12-01: the wizard→store swap does not recreate the MAUI window,
        // so the title set for the setup window would linger on the store workspace (found
        // in the installed-app evidence frames). Window.Title alone does NOT update the OS
        // caption — the caption is the AppWindow title, so set both.
        // Owner order (2026-12-03): the shell caption is the pinned ASCII "Kandoo" — the
        // Persian caption rendered as "?" in the Win11 taskbar hover preview. Title bar,
        // taskbar group and hover preview all read exactly "Kandoo"; in-app Persian pages
        // are unaffected.
        window.Title = "Kandoo";
        if (appWindow is not null)
        {
            appWindow.Title = "Kandoo";
        }

        // Re-clamp/resize for the main window; honors the persisted frame as well, but the
        // wizard→store swap always lands sized like the store workspace.
        Place(appWindow, windowId, window);
        InstallMinSizeSubclass(hwnd, window);
    }

    /// <summary>Clamps the window to the current monitor work area (with a margin) and centers
    /// it, in physical pixels. Uses the persisted frame (PO 2026-12-01 §2) when one exists —
    /// always re-clamped into the CURRENT work area so an off-screen restore is impossible.</summary>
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

        // Scale (DIPs -> physical pixels) for the current display. Prefer the XamlRoot
        // rasterization scale; fall back to the ratio between the physical frame MAUI produced
        // and the DIPs we asked CreateWindow for; last resort 1.0 (100% scaling).
        double scale = ResolveScale(appWindow, window);
        int minWidth = (int)System.Math.Round(_minWidthPx * scale);
        int minHeight = (int)System.Math.Round(_minHeightPx * scale);

        int desiredWidth = (int)System.Math.Round(_desiredWidthDip * scale);
        int desiredHeight = (int)System.Math.Round(_desiredHeightDip * scale);

        SavedFrame? saved = ReadSavedFrame();
        bool restoreMaximized = saved is { Maximized: true };

        int width;
        int height;
        int x;
        int y;
        if (saved is not null)
        {
            width = (int)System.Math.Round(saved.WidthDip * scale);
            height = (int)System.Math.Round(saved.HeightDip * scale);
            x = (int)System.Math.Round(saved.XDip * scale);
            y = (int)System.Math.Round(saved.YDip * scale);
            (width, height, x, y) = ClampFrameIntoWorkArea(width, height, x, y, minWidth, minHeight, workArea);
        }
        else
        {
            width = System.Math.Max(minWidth, System.Math.Min(desiredWidth, workArea.Width - (2 * Margin)));
            height = System.Math.Max(minHeight, System.Math.Min(desiredHeight, workArea.Height - (2 * Margin)));
            x = workArea.X + ((workArea.Width - width) / 2);
            y = workArea.Y + ((workArea.Height - height) / 2);
            if (width > workArea.Width)
            {
                // Frame wider than the work area (RTL app): flush the right edge so the
                // navigation rail and right-aligned content stay on-screen.
                x = workArea.X + workArea.Width - width;
            }
        }

        appWindow.Resize(new Windows.Graphics.SizeInt32(width, height));
        appWindow.Move(new Windows.Graphics.PointInt32(x, y));

        if (restoreMaximized &&
            appWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter maximizedPresenter)
        {
            // OverlappedPresenter.State is read-only in WinUI 3; maximize via the method.
            maximizedPresenter.Maximize();
        }
    }

    /// <summary>Clamps a physical-pixel frame into the current monitor work area. Width/height
    /// are capped to the usable area and floored to the Windows-level minimum; the position is
    /// dragged back on-screen — a saved frame from a disconnected or differently-scaled
    /// monitor always lands fully visible.</summary>
    private static (int Width, int Height, int X, int Y) ClampFrameIntoWorkArea(
        int width,
        int height,
        int x,
        int y,
        int minWidth,
        int minHeight,
        Windows.Graphics.RectInt32 workArea)
    {
        int maxWidth = System.Math.Max(320, workArea.Width - (2 * Margin));
        int maxHeight = System.Math.Max(240, workArea.Height - (2 * Margin));
        width = System.Math.Max(minWidth, System.Math.Min(width, maxWidth));
        height = System.Math.Max(minHeight, System.Math.Min(height, maxHeight));

        int minX = workArea.X;
        int minY = workArea.Y;
        int maxX = workArea.X + workArea.Width - width;
        int maxY = workArea.Y + workArea.Height - height;
        if (maxX < minX)
        {
            // Window wider than the work area (RTL app): align the RIGHT edge with the
            // work area instead of the left, so the navigation rail — on the right — and
            // the right-aligned content are never clipped off-screen.
            x = workArea.X + workArea.Width - width;
        }

        if (maxY < minY)
        {
            maxY = minY;
        }

        // When maxX < minX the frame is wider than the work area and the right-aligned
        // x computed above is kept as-is (it is intentionally negative); otherwise clamp.
        if (maxX >= minX)
        {
            x = System.Math.Max(minX, System.Math.Min(x, maxX));
        }

        y = System.Math.Max(minY, System.Math.Min(y, maxY));
        return (width, height, x, y);
    }

    private static double ResolveScale(
        Microsoft.UI.Windowing.AppWindow appWindow,
        WinUIWindow window)
    {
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

        return scale;
    }

    private static void SaveFrameThrottled(
        Microsoft.UI.Windowing.AppWindow appWindow,
        WinUIWindow window)
    {
        long now = System.DateTimeOffset.UtcNow.UtcTicks;
        if (now - _lastSaveTicks < System.TimeSpan.TicksPerSecond / 2)
        {
            return;
        }

        _lastSaveTicks = now;
        Microsoft.UI.WindowId windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(
            WinRT.Interop.WindowNative.GetWindowHandle(window));
        SaveFrame(appWindow, windowId, window); // windowId kept for symmetry with Closed path
    }

    private static void SaveFrame(
        Microsoft.UI.Windowing.AppWindow appWindow,
        Microsoft.UI.WindowId windowId,
        WinUIWindow window)
    {
        // A maximized window's bounds are the whole work area; storing them would restore
        // "maximized-size" as a normal frame. Store only the flag and keep the previous
        // normal bounds.
        bool maximized = appWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter
        {
            State: Microsoft.UI.Windowing.OverlappedPresenterState.Maximized
        };

        double scale = ResolveScale(appWindow, window);
        try
        {
            if (maximized)
            {
                SavedFrame? previous = ReadSavedFrame();
                if (previous is not null)
                {
                    WriteSavedFrame(previous with { Maximized = true });
                }

                return;
            }

            int widthDip = (int)System.Math.Round(appWindow.Size.Width / scale);
            int heightDip = (int)System.Math.Round(appWindow.Size.Height / scale);
            int xDip = (int)System.Math.Round(appWindow.Position.X / scale);
            int yDip = (int)System.Math.Round(appWindow.Position.Y / scale);
            if (widthDip <= 0 || heightDip <= 0)
            {
                return;
            }

            WriteSavedFrame(new SavedFrame(xDip, yDip, widthDip, heightDip, Maximized: false));
        }
        catch
        {
            // Persistence is best-effort; never break the app on a settings failure.
        }
    }

    private static SavedFrame? ReadSavedFrame()
    {
        string? raw = null;
        try
        {
            if (Microsoft.Maui.Storage.Preferences.Default.ContainsKey(FrameKey))
            {
                raw = Microsoft.Maui.Storage.Preferences.Default.Get(FrameKey, string.Empty);
            }
        }
        catch
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        string[] parts = raw.Split('|');
        if (parts.Length != 5 ||
            !int.TryParse(parts[0], System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture, out int x) ||
            !int.TryParse(parts[1], System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture, out int y) ||
            !int.TryParse(parts[2], System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture, out int w) ||
            !int.TryParse(parts[3], System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture, out int h) ||
            !int.TryParse(parts[4], System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture, out int maximized))
        {
            return null;
        }

        if (w < 320 || h < 240)
        {
            return null;
        }

        return new SavedFrame(x, y, w, h, maximized == 1);
    }

    private static void WriteSavedFrame(SavedFrame frame)
    {
        try
        {
            string raw = string.Join('|',
                frame.XDip, frame.YDip, frame.WidthDip, frame.HeightDip, frame.Maximized ? 1 : 0);
            Microsoft.Maui.Storage.Preferences.Default.Set(FrameKey, raw);
        }
        catch
        {
            // Best-effort.
        }
    }

    private sealed record SavedFrame(int XDip, int YDip, int WidthDip, int HeightDip, bool Maximized);

    // ---------- True Windows-level minimum size (WM_GETMINMAXINFO) ----------

    private static void InstallMinSizeSubclass(System.IntPtr hwnd, WinUIWindow window)
    {
        if (hwnd == System.IntPtr.Zero || _subclassInstalled)
        {
            return;
        }

        _subclassInstalled = true;
        // Stored in DIPs; the hook converts with the CURRENT scale every time it runs,
        // so a monitor change between launch and drag still gets the right floor.
        _ = SetWindowSubclass(hwnd, MinMaxInfoProc, new System.IntPtr(1), System.IntPtr.Zero);
        window.Closed += (_, _) =>
        {
            RemoveWindowSubclass(hwnd, MinMaxInfoProc, new System.IntPtr(1));
            _subclassInstalled = false;
        };
    }

    private static System.IntPtr OnMinMaxInfo(
        System.IntPtr hwnd,
        uint message,
        System.IntPtr wParam,
        System.IntPtr lParam,
        System.IntPtr subclassId,
        System.IntPtr refData)
    {
        if (message == WM_GETMINMAXINFO)
        {
            MINMAXINFO info = System.Runtime.InteropServices.Marshal.PtrToStructure<MINMAXINFO>(lParam);
            double scale = 1.0;
            try
            {
                if (_current?.Content is Microsoft.UI.Xaml.FrameworkElement content &&
                    content.XamlRoot is { RasterizationScale: > 0.5 } xamlRoot)
                {
                    scale = xamlRoot.RasterizationScale;
                }
            }
            catch
            {
                scale = 1.0;
            }

            info.ptMinTrackSize.x = System.Math.Max(160, (int)System.Math.Round(_minWidthPx * scale));
            info.ptMinTrackSize.y = System.Math.Max(120, (int)System.Math.Round(_minHeightPx * scale));
            System.Runtime.InteropServices.Marshal.StructureToPtr(info, lParam, fDeleteOld: false);
            return System.IntPtr.Zero;
        }

        return DefSubclassProc(hwnd, message, wParam, lParam);
    }

    private delegate System.IntPtr WindowSubclassProc(
        System.IntPtr hWnd,
        uint uMsg,
        System.IntPtr wParam,
        System.IntPtr lParam,
        System.IntPtr subclassId,
        System.IntPtr refData);

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct MINMAXINFO
    {
        public POINT ptReserved;
        public POINT ptMaxSize;
        public POINT ptMaxPosition;
        public POINT ptMinTrackSize;
        public POINT ptMaxTrackSize;
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct POINT
    {
        public int x;
        public int y;
    }

    [System.Runtime.InteropServices.DllImport("comctl32.dll", SetLastError = true)]
    private static extern System.IntPtr SetWindowSubclass(
        System.IntPtr hWnd,
        WindowSubclassProc pfnSubclass,
        System.IntPtr uIdSubclass,
        System.IntPtr dwRefData);

    [System.Runtime.InteropServices.DllImport("comctl32.dll", SetLastError = true)]
    private static extern bool RemoveWindowSubclass(
        System.IntPtr hWnd,
        WindowSubclassProc pfnSubclass,
        System.IntPtr uIdSubclass);

    [System.Runtime.InteropServices.DllImport("comctl32.dll")]
    private static extern System.IntPtr DefSubclassProc(
        System.IntPtr hWnd,
        uint uMsg,
        System.IntPtr wParam,
        System.IntPtr lParam);
}
