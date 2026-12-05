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
        var navigation = new NavigationPage(root)
        {
            BarBackgroundColor = dark ? Color.FromArgb("#2A221C") : Color.FromArgb("#FFF8E7"),
            BarTextColor = dark ? Color.FromArgb("#F4EBDD") : Color.FromArgb("#2B1D0E"),
        };

        // PM 2026-12-05 finding (الف): the rail PUSHES section pages (MainPage.xaml.cs) and a
        // pushed page defaults to HasNavigationBar=true, so MAUI turned the platform toolbar
        // visible on the Main window — painting the duplicate «فاکتور دیجیتال کندو» strip the
        // PO ordered removed. The documented design above says EVERY page hides the platform
        // bar, so hide it for every pushed page too (the toolbar tracker observes this
        // property, so the change takes effect as soon as it is set). Navigation itself is
        // untouched: the stack, PopAsync and the KandooTopBar «بازگشت» chip keep working.
        navigation.Pushed += (_, args) => NavigationPage.SetHasNavigationBar(args.Page, false);
        return navigation;
    }
}
