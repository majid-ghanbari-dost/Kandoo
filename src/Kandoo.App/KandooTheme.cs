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
            // PO 2026-12-29: switching the theme must not throw the user back to the home page,
            // so while any other page is open the rebuild waits until they return.
            if (changed)
            {
                app.Dispatcher.Dispatch(RebuildOrDefer);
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
    private static bool _rebuildPending;
    private static NavigationPage? _watchedNavigation;

    /// <summary>Pages that can hold input the user has typed and not yet saved or sent.</summary>
    private static bool HoldsUnsavedInput(Page? page) =>
        page is CreateInvoicePage or AndroidStoreProductCreatePage or AndroidStoreReturnPage
            or ReviewQueuePage or ProductEditorPage or CustomerOtpPage;

    private static Page? TopPage(Application app)
    {
        if (app.MainPage is NavigationPage navigation)
        {
            var modal = navigation.Navigation.ModalStack.LastOrDefault();
            return modal ?? navigation.CurrentPage;
        }

        return app.MainPage;
    }

    /// <summary>A rebuild replaces the whole stack, so it waits while the user is away from home.</summary>
    private static bool MustWait(Application app) =>
        HoldsUnsavedInput(TopPage(app)) ||
        app.MainPage is NavigationPage { Navigation: { } stack } &&
            (stack.NavigationStack.Count > 1 || stack.ModalStack.Count > 0);

    private static void RebuildOrDefer()
    {
        var app = Application.Current;
        if (app is null)
        {
            return;
        }

        if (MustWait(app))
        {
            _rebuildPending = true;
            WatchNavigation(app);
            return;
        }

        _rebuildPending = false;
        RebuildPhonePagesForTheme();
    }

    private static void WatchNavigation(Application app)
    {
        if (app.MainPage is not NavigationPage navigation || ReferenceEquals(navigation, _watchedNavigation))
        {
            return;
        }

        _watchedNavigation = navigation;
        navigation.Popped += (_, _) => app.Dispatcher.Dispatch(ApplyPendingRebuild);
        navigation.PoppedToRoot += (_, _) => app.Dispatcher.Dispatch(ApplyPendingRebuild);
        app.ModalPopped += (_, _) => app.Dispatcher.Dispatch(ApplyPendingRebuild);
    }

    private static void ApplyPendingRebuild()
    {
        var app = Application.Current;
        if (!_rebuildPending || app is null || MustWait(app))
        {
            return;
        }

        _rebuildPending = false;
        RebuildPhonePagesForTheme();
    }

    private static void RebuildPhonePagesForTheme()
    {
        try
        {
            var app = Application.Current;
            if (app is null)
            {
                return;
            }

            IUserProfileStore profiles = new PreferencesUserProfileStore();
            var profile = profiles.Load();
            if (profile is null)
            {
                return;
            }

            _watchedNavigation = null;
            app.MainPage = KandooNavigation.Create(RoleStartPages.HomeFor(profile, profiles));
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine($"Theme rebuild skipped: {exception.Message}");
        }
    }
#endif
}
