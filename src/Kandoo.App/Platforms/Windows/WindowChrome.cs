// C-DESIGN: Applies UI-QUALITY-SPEC §1 chrome to the WinUI window created by MAUI.
// Title bar allowed pairs: ink #2B1D0E background with cream #FFF8E7 text, or cream
// background with ink text. White text on cream is forbidden. Contrast >= 4.5:1.
// Setup window: about 960 x 800, minimum 800 x 700, resizable, centered (M-016 §2).
// Main window: default 1280 x 800, minimum 1100 x 720.
// NOTE: everything is fully qualified — MAUI's implicit usings (Microsoft.Maui.Graphics.Color,
// Microsoft.Maui.Controls.Window) collide with Windows.UI.Color / Microsoft.UI.Xaml.Window.

using WinUIColor = Windows.UI.Color;
using WinUIWindow = Microsoft.UI.Xaml.Window;

namespace Kandoo.App.WinUI;

internal static class WindowChrome
{
    private static WinUIWindow? _current;

    // Ink background #2B1D0E, cream text #FFF8E7 — the one allowed dark pair from the spec.
    private static readonly WinUIColor InkBackground = WinUIColor.FromArgb(255, 0x2B, 0x1D, 0x0E);
    private static readonly WinUIColor CreamForeground = WinUIColor.FromArgb(255, 0xFF, 0xF8, 0xE7);
    private static readonly WinUIColor HoneyHover = WinUIColor.FromArgb(255, 0xF2, 0xA9, 0x00);
    private static readonly WinUIColor WaxPressed = WinUIColor.FromArgb(255, 0xF5, 0xE9, 0xC8);

    public static void Configure(WinUIWindow window, bool isSetup)
    {
        if (window is null)
        {
            return;
        }

        System.IntPtr hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
        Microsoft.UI.WindowId windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hwnd);
        Microsoft.UI.Windowing.AppWindow appWindow = Microsoft.UI.Windowing.AppWindow.GetFromWindowId(windowId);
        if (appWindow is null)
        {
            return;
        }

        // Title bar colors. Guarded because color customization is only supported on
        // Windows 11 (and Windows 10 with Windows App SDK 1.2+). The system default otherwise.
        if (Microsoft.UI.Windowing.AppWindowTitleBar.IsCustomizationSupported())
        {
            Microsoft.UI.Windowing.AppWindowTitleBar titleBar = appWindow.TitleBar;
            titleBar.BackgroundColor = InkBackground;
            titleBar.ForegroundColor = CreamForeground;
            titleBar.InactiveBackgroundColor = InkBackground;
            titleBar.InactiveForegroundColor = CreamForeground;
            titleBar.ButtonBackgroundColor = InkBackground;
            titleBar.ButtonForegroundColor = CreamForeground;
            titleBar.ButtonHoverBackgroundColor = HoneyHover;
            titleBar.ButtonHoverForegroundColor = InkBackground;
            titleBar.ButtonPressedBackgroundColor = WaxPressed;
            titleBar.ButtonPressedForegroundColor = InkBackground;
            titleBar.ButtonInactiveBackgroundColor = InkBackground;
            titleBar.ButtonInactiveForegroundColor = CreamForeground;
        }

        _current = window;

        // C-DESIGN: the brand logo is the window icon (spec §1). kandoo.ico is copied next to
        // the exe by the csproj (None item); guard with File.Exists so a missing file never
        // breaks window creation.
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

        int width = isSetup ? 960 : 1280;
        int height = isSetup ? 800 : 800;

        if (isSetup && appWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter)
        {
            // Resizable with a minimum (MAUI Window.MinimumWidth/Height = 800 x 700).
            presenter.IsResizable = true;
            presenter.IsMaximizable = true;
        }

        appWindow.Resize(new Windows.Graphics.SizeInt32(width, height));
        Center(appWindow, windowId, width, height);
    }

    /// <summary>Switches the window from the fixed Setup chrome to the main-app chrome
    /// (1280 x 800 default, resizable). Called when the wizard finishes. No-op if the
    /// lifecycle hook never ran.</summary>
    public static void ApplyMainChrome()
    {
        WinUIWindow? window = _current;
        if (window is null)
        {
            return;
        }

        System.IntPtr hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
        Microsoft.UI.WindowId windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hwnd);
        Microsoft.UI.Windowing.AppWindow appWindow = Microsoft.UI.Windowing.AppWindow.GetFromWindowId(windowId);
        if (appWindow is null)
        {
            return;
        }

        if (appWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter)
        {
            presenter.IsResizable = true;
            presenter.IsMaximizable = true;
        }

        appWindow.Resize(new Windows.Graphics.SizeInt32(1280, 800));
    }

    private static void Center(
        Microsoft.UI.Windowing.AppWindow appWindow,
        Microsoft.UI.WindowId windowId,
        int width,
        int height)
    {
        Microsoft.UI.Windowing.DisplayArea? displayArea = Microsoft.UI.Windowing.DisplayArea.GetFromWindowId(
            windowId,
            Microsoft.UI.Windowing.DisplayAreaFallback.Primary);
        if (displayArea is null)
        {
            return;
        }

        Windows.Graphics.RectInt32 workArea = displayArea.WorkArea;
        appWindow.Move(new Windows.Graphics.PointInt32(
            workArea.X + ((workArea.Width - width) / 2),
            workArea.Y + ((workArea.Height - height) / 2)));
    }
}
