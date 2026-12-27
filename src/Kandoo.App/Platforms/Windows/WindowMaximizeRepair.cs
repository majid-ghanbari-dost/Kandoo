namespace Kandoo.App;

/// <summary>
/// PO 2026-12-28 (screens 58-59): finishing setup in a maximized window re-sized the frame
/// while it stayed flagged as maximized, so it no longer covered the screen. A maximized
/// window that is smaller than the work area is restored and maximized again.
/// </summary>
internal static class WindowMaximizeRepair
{
    public static void Schedule()
    {
        Microsoft.Maui.Controls.Application.Current?.Dispatcher.DispatchDelayed(
            TimeSpan.FromMilliseconds(400), Repair);
    }

    private static void Repair()
    {
        try
        {
            var application = Microsoft.Maui.Controls.Application.Current;
            if (application is null)
            {
                return;
            }

            foreach (var window in application.Windows)
            {
                if (window.Handler?.PlatformView is not Microsoft.UI.Xaml.Window native)
                {
                    continue;
                }

                var handle = WinRT.Interop.WindowNative.GetWindowHandle(native);
                var id = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(handle);
                var appWindow = Microsoft.UI.Windowing.AppWindow.GetFromWindowId(id);
                if (appWindow?.Presenter is not Microsoft.UI.Windowing.OverlappedPresenter presenter ||
                    presenter.State != Microsoft.UI.Windowing.OverlappedPresenterState.Maximized)
                {
                    continue;
                }

                var area = Microsoft.UI.Windowing.DisplayArea.GetFromWindowId(
                    id, Microsoft.UI.Windowing.DisplayAreaFallback.Primary);
                if (area is not null &&
                    (appWindow.Size.Width < area.WorkArea.Width || appWindow.Size.Height < area.WorkArea.Height))
                {
                    presenter.Restore();
                    presenter.Maximize();
                }
            }
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine($"WindowMaximizeRepair skipped: {exception.Message}");
        }
    }
}
