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
                app.Dispatcher.Dispatch(RebuildPhoneHomeForTheme);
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
    /// <summary>
    /// PO 2026-12-30: rebuild the home page at the moment of the switch, underneath the page
    /// the user is on. Rebuilding on the way back made the home page flash and jump to its top.
    /// The scroll position of the old home page is carried over.
    /// </summary>
    private static void RebuildPhoneHomeForTheme()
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
            if (profile is null)
            {
                return;
            }

            var stack = navigation.Navigation;
            var oldHome = stack.NavigationStack[0];
            double scrollY = FindScroll(oldHome as IVisualTreeElement)?.ScrollY ?? 0;

            if (stack.NavigationStack.Count == 1)
            {
                var home = RoleStartPages.HomeFor(profile, profiles);
                app.MainPage = KandooNavigation.Create(home);
                RestoreScroll(home, scrollY);
                return;
            }

            var replacement = RoleStartPages.HomeFor(profile, profiles);
            NavigationPage.SetHasNavigationBar(replacement, false);
            if (replacement is ContentPage content)
            {
                KandooTopBar.Attach(content);
            }

            stack.InsertPageBefore(replacement, oldHome);
            stack.RemovePage(oldHome);
            RestoreScroll(replacement, scrollY);
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine($"Theme rebuild skipped: {exception.Message}");
        }
    }

    private static ScrollView? FindScroll(IVisualTreeElement? element)
    {
        if (element is null)
        {
            return null;
        }

        if (element is ScrollView scroll)
        {
            return scroll;
        }

        return element.GetVisualChildren().Select(FindScroll).FirstOrDefault(found => found is not null);
    }

    private static void RestoreScroll(Page page, double scrollY)
    {
        if (scrollY <= 0)
        {
            return;
        }

        EventHandler? restore = null;
        restore = (_, _) =>
        {
            page.Appearing -= restore;
            // The home page fills its lists after it appears.
            page.Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(250), async () =>
            {
                if (FindScroll(page as IVisualTreeElement) is { } target)
                {
                    await target.ScrollToAsync(0, scrollY, false);
                }
            });
        };
        page.Appearing += restore;
    }
#endif
}
