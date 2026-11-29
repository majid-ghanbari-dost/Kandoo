using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Graphics;

namespace Kandoo.App.WinUI;

/// <summary>
/// C-DESIGN: Applies UI-QUALITY-SPEC §1 chrome to a WinUI window created by MAUI.
/// Title bar allowed pairs: ink #2B1D0E background with cream #FFF8E7 text, or cream
/// background with ink text. White text on cream is forbidden. Contrast >= 4.5:1.
/// Setup window: fixed 760 x 820, not resizable/maximizable, centered.
/// Main window: default 1280 x 800, minimum 1100 x 720.
/// </summary>
internal static class WindowChrome
{
    // Ink background #2B1D0E, cream text #FFF8E7 — the one allowed dark pair from the spec.
    private static readonly Color InkBackground = ColorHelper.FromArgb(255, 0x2B, 0x1D, 0x0E);
    private static readonly Color CreamForeground = ColorHelper.FromArgb(255, 0xFF, 0xF8, 0xE7);
    private static readonly Color HoneyHover = ColorHelper.FromArgb(255, 0xF2, 0xA9, 0x00);
    private static readonly Color WaxPressed = ColorHelper.FromArgb(255, 0xF5, 0xE9, 0xC8);

    public static void Configure(Window window, bool isSetup)
    {
        if (window is null)
        {
            return;
        }

        IntPtr hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
        WindowId windowId = Win32Interop.GetWindowIdFromWindow(hwnd);
        AppWindow appWindow = AppWindow.GetFromWindowId(windowId);
        if (appWindow is null)
        {
            return;
        }

        // Title bar colors. Guarded because color customization is only supported on
        // Windows 11 (and Windows 10 with Windows App SDK 1.2+). The system default otherwise.
        if (AppWindowTitleBar.IsCustomizationSupported())
        {
            AppWindowTitleBar titleBar = appWindow.TitleBar;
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

        if (isSetup)
        {
            // Fixed size, not resizable, not maximizable, centered on the work area.
            if (appWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.IsResizable = false;
                presenter.IsMaximizable = false;
            }

            appWindow.Resize(new SizeInt32(760, 820));
            Center(appWindow, windowId, 760, 820);
        }
        else
        {
            appWindow.Resize(new SizeInt32(1280, 800));
            Center(appWindow, windowId, 1280, 800);
        }
    }

    private static void Center(AppWindow appWindow, WindowId windowId, int width, int height)
    {
        DisplayArea? displayArea = DisplayArea.GetFromWindowId(windowId, DisplayAreaFallback.Primary);
        if (displayArea is null)
        {
            return;
        }

        RectInt32 workArea = displayArea.WorkArea;
        appWindow.Move(new PointInt32(
            workArea.X + ((workArea.Width - width) / 2),
            workArea.Y + ((workArea.Height - height) / 2)));
    }
}
