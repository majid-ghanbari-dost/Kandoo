using Microsoft.Maui.Storage;

namespace Kandoo.App;

/// <summary>
/// Persists the review-queue data mode chosen by the user in
/// «عیب‌یابی و ابزار توسعه‌دهنده» (Settings). The store workspace reads it to decide
/// between demo rows and live Hub rows; when nothing is saved, a stored Hub session
/// implies real mode, otherwise the workspace opens in clearly-marked demo mode.
/// </summary>
public static class ReviewModeStore
{
    public const string PreferenceKey = "kandoo.review.mode";

    public static string GetSaved()
    {
        try
        {
            return Preferences.Default.Get(PreferenceKey, string.Empty);
        }
        catch
        {
            return string.Empty;
        }
    }

    public static void Save(bool real)
    {
        try
        {
            Preferences.Default.Set(PreferenceKey, real ? "real" : "demo");
        }
        catch
        {
            // Preference failure never breaks the UI.
        }
    }

    public static bool ShouldRunReal()
    {
        var saved = GetSaved();
        if (saved == "real")
        {
            return true;
        }

        if (saved == "demo")
        {
            return false;
        }

        return HubConnectionResolver.Resolve() is not null;
    }
}
