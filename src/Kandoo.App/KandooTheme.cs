using Microsoft.Maui.Storage;

namespace Kandoo.App;

/// <summary>
/// PO 2026-12-01 Stage-2 C-DESIGN §4 — theme policy for the whole app.
///   * First install default: LIGHT (a dark preference is never imposed).
///   * The user's choice is persisted (kandoo.theme.v1) and re-applied on every launch.
///   * KANDOO_THEME=light|dark (CI/screenshot harness hook) wins over everything.
/// The switch itself lives in the shared top bar (KandooTopBar) so every page carries it.
/// </summary>
internal static class KandooTheme
{
    public const string PreferenceKey = "kandoo.theme.v1";

    /// <summary>Reads the effective theme at startup; persists nothing by itself.</summary>
    public static AppTheme ResolveStartup()
    {
        var forced = Environment.GetEnvironmentVariable("KANDOO_THEME");
        if (string.Equals(forced, "dark", StringComparison.OrdinalIgnoreCase))
        {
            return AppTheme.Dark;
        }

        if (string.Equals(forced, "light", StringComparison.OrdinalIgnoreCase))
        {
            return AppTheme.Light;
        }

        try
        {
            var saved = Preferences.Default.Get(PreferenceKey, "light");
            return string.Equals(saved, "dark", StringComparison.OrdinalIgnoreCase) ? AppTheme.Dark : AppTheme.Light;
        }
        catch
        {
            return AppTheme.Light; // persistence failure must not flip the install to dark
        }
    }

    public static AppTheme Current()
    {
        Application? current = Application.Current;
        if (current is null)
        {
            return AppTheme.Light;
        }

        return current.UserAppTheme == AppTheme.Unspecified ? AppTheme.Light : current.UserAppTheme;
    }

    public static void Set(AppTheme theme)
    {
        var value = theme == AppTheme.Dark ? "dark" : "light";
        try
        {
            Preferences.Default.Set(PreferenceKey, value);
        }
        catch
        {
            // Persistence failure never breaks the running app; the in-memory switch still applies.
        }

        if (Application.Current is { } app)
        {
            var changed = app.UserAppTheme != theme;
            app.UserAppTheme = theme;
#if ANDROID
            // PO Android test 2026-12-21 (PM, M-049 Task 2): the phone store pages are built in C#
            // with the theme colours of the moment they are created, so after a switch the old
            // pages kept the previous theme. The home page is therefore rebuilt in the new theme.
            if (changed)
            {
                app.Dispatcher.Dispatch(RebuildHomeForTheme);
            }
#endif
        }
    }

    public static AppTheme Toggle()
    {
        var next = Current() == AppTheme.Dark ? AppTheme.Light : AppTheme.Dark;
        Set(next);
        return next;
    }

#if ANDROID
    // PO 2026-12-29 and 2026-12-30: switching the theme must neither leave the current page nor
    // make the home page reload in front of the user when they return. So the home page under an
    // open page is replaced at once, while it is hidden, and keeps its scroll position.
    private static void RebuildHomeForTheme()
    {
        try
        {
            var app = Application.Current;
            if (app?.MainPage is not NavigationPage navigation)
            {
                return;
            }

            IUserProfileStore profiles = new PreferencesUserProfileStore();
            var profile = profiles.Load();
            var oldHome = navigation.Navigation.NavigationStack.FirstOrDefault();
            if (profile is null || oldHome is null)
            {
                return;
            }

            double offset = FindScroll(oldHome)?.ScrollY ?? 0;
            var home = RoleStartPages.HomeFor(profile, profiles);
            if (offset > 0)
            {
                RestoreScroll(home, offset);
            }

            if (ReferenceEquals(navigation.CurrentPage, oldHome))
            {
                app.MainPage = KandooNavigation.Create(home);
                return;
            }

            NavigationPage.SetHasNavigationBar(home, false);
            if (home is ContentPage content)
            {
                KandooTopBar.Attach(content);
            }

            navigation.Navigation.InsertPageBefore(home, oldHome);
            navigation.Navigation.RemovePage(oldHome);
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine($"Theme rebuild skipped: {exception.Message}");
        }
    }

    private static void RestoreScroll(Page page, double offset)
    {
        EventHandler? restore = null;
        restore = (_, _) =>
        {
            page.Appearing -= restore;
            page.Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(150), async () =>
            {
                if (FindScroll(page) is { } scroll)
                {
                    await scroll.ScrollToAsync(0, offset, false);
                }
            });
        };
        page.Appearing += restore;
    }

    private static ScrollView? FindScroll(IVisualTreeElement element) =>
        element as ScrollView ??
        element.GetVisualChildren().Select(FindScroll).FirstOrDefault(found => found is not null);
#endif
}
