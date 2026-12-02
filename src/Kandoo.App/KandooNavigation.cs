namespace Kandoo.App;

/// <summary>
/// Single choke point for the root NavigationPage. Every page hides the platform bar and
/// carries the shared KandooTopBar instead (real-history «بازگشت» while pushed, Moon/Sun
/// theme toggle at the far end — PO 2026-12-01 Stage-2 §4/§6). The root additionally
/// carries no back affordance. KandooTheme owns light/dark (Light default, persisted).
/// </summary>
internal static class KandooNavigation
{
    public static NavigationPage Create(Page root, string? windowTitle = null)
    {
        NavigationPage.SetHasNavigationBar(root, false);
        if (root is ContentPage contentRoot)
        {
            KandooTopBar.Attach(contentRoot);
        }

        if (windowTitle is not null && Application.Current is { } app)
        {
            // MAUI re-applies the MAUI Window.Title to the OS caption; setting
            // AppWindow.Title directly is overwritten on the next handler sync.
            foreach (var window in app.Windows)
            {
                window.Title = windowTitle;
            }
        }

        bool dark = KandooTheme.Current() == AppTheme.Dark;
        return new NavigationPage(root)
        {
            BarBackgroundColor = dark ? Color.FromArgb("#2A221C") : Color.FromArgb("#FFF8E7"),
            BarTextColor = dark ? Color.FromArgb("#F4EBDD") : Color.FromArgb("#2B1D0E"),
        };
    }
}
