namespace Kandoo.App;

/// <summary>
/// Single choke point for the root NavigationPage (PO C-DESIGN 2026-12-01 §3 follow-up —
/// real-install evidence showed the platform title bar rendering the page title with
/// system-default colors, i.e. near-black text, which is unreadable on the dark page when
/// the app forces a theme opposite to the OS (KANDOO_THEME / prefers-dark). Roots carry no
/// back affordance, so their bar is hidden outright; pushed sub-pages keep the platform
/// bar (it is their back affordance) with the themed colors as a best effort.
/// </summary>
internal static class KandooNavigation
{
    public static NavigationPage Create(Page root, string? windowTitle = null)
    {
        NavigationPage.SetHasNavigationBar(root, false);
        if (windowTitle is not null && Application.Current is { } app)
        {
            // MAUI re-applies the MAUI Window.Title to the OS caption; setting
            // AppWindow.Title directly is overwritten on the next handler sync.
            foreach (var window in app.Windows)
            {
                window.Title = windowTitle;
            }
        }

        bool dark = IsDark();
        return new NavigationPage(root)
        {
            BarBackgroundColor = dark ? Color.FromArgb("#2A221C") : Color.FromArgb("#FFF8E7"),
            BarTextColor = dark ? Color.FromArgb("#F4EBDD") : Color.FromArgb("#2B1D0E"),
        };
    }

    private static bool IsDark()
    {
        Application? current = Application.Current;
        if (current is null)
        {
            return false;
        }

        return current.UserAppTheme == AppTheme.Dark ||
               (current.UserAppTheme == AppTheme.Unspecified && current.RequestedTheme == AppTheme.Dark);
    }
}
