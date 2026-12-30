namespace Kandoo.App;

/// <summary>
/// Single choke point for the root NavigationPage. Every page hides the platform bar and
/// carries the shared KandooTopBar instead (real-history «بازگشت» while pushed, Moon/Sun
/// theme toggle at the far end — PO 2026-12-01 Stage-2 §4/§6). The root additionally
/// carries no back affordance. KandooTheme owns light/dark (Light default, persisted).
/// </summary>
internal static class KandooNavigation
{
    private static bool _watchingAppearances;

    public static NavigationPage Create(Page root, string? windowTitle = null)
    {
        // PO 2026-12-29 (screens 79-80): the column must not depend on how a page was reached.
        if (!_watchingAppearances && Application.Current is { } current)
        {
            _watchingAppearances = true;
            current.PageAppearing += (_, page) =>
            {
                ContentColumnFit.Apply(page);
#if ANDROID
                PhoneLayout.Apply(page);
                PhoneRadioButtons.Apply(page);
#endif
            };
        }

        NavigationPage.SetHasNavigationBar(root, false);
        if (root is ContentPage contentRoot)
        {
            KandooTopBar.Attach(contentRoot);
            ContentColumnFit.Apply(contentRoot);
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
        // pushed page defaults to HasNavigationBar=true + HasBackButton=true, so MAUI turned the
        // platform toolbar (the duplicate «فاکتور دیجیتال کندو» strip) AND the WinUI back chevron
        // visible on the Main window. The documented design above says EVERY page hides the
        // platform bar, so hide both for every pushed page at the source (the toolbar tracker
        // observes these properties, so the change takes effect immediately): with the toolbar
        // collapsed, MAUI's own bindings collapse the header content and the chevron — no
        // platform-level fighting. Navigation itself is untouched: the stack, PopAsync and the
        // KandooTopBar «بازگشت» chip keep working.
        navigation.Pushed += (_, args) =>
        {
            NavigationPage.SetHasNavigationBar(args.Page, false);
            NavigationPage.SetHasBackButton(args.Page, false);
            // PO 2026-12-18: one fixed-width centred column on every rail page.
            ContentColumnFit.Apply(args.Page);
        };
        // PO 2026-12-28 (screens 60-66): switching from one rail tab to another inserts the
        // destination and POPS the current page, so Pushed never fires and the column shrank
        // or stretched to its content. Fit the page that the pop reveals.
        navigation.Popped += (_, _) =>
        {
            if (navigation.CurrentPage is { } revealed)
            {
                NavigationPage.SetHasNavigationBar(revealed, false);
                NavigationPage.SetHasBackButton(revealed, false);
                ContentColumnFit.Apply(revealed);
            }
        };
#if WINDOWS
        WindowMaximizeRepair.Schedule();
#endif
        return navigation;
    }
}
