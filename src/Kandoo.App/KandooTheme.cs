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
            // pages kept the previous theme (dark page under a light bar, unreadable chips). The
            // phone therefore rebuilds its pages in the new theme at once.
            if (changed)
            {
                app.Dispatcher.Dispatch(RebuildPhonePagesForTheme);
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

            app.MainPage = KandooNavigation.Create(RoleStartPages.HomeFor(profile, profiles));
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine($"Theme rebuild skipped: {exception.Message}");
        }
    }
#endif
}
