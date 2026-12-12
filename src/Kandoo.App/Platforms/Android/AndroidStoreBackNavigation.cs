using Microsoft.Maui.Controls;

namespace Kandoo.App;

/// <summary>
/// Shared Android store back path. Both the in-page control and Android system-back
/// overrides call this method, so a dirty form gets one prompt and every leave pops
/// exactly the page that opened it.
/// </summary>
internal static class AndroidStoreBackNavigation
{
    public const string UnsavedQuestion = StoreLeaveGuardPrompt.Question;
    public const string StayChoice = StoreLeaveGuardPrompt.Stay;
    public const string LeaveChoice = StoreLeaveGuardPrompt.Leave;

    public static bool CanNavigateBack(Page page)
    {
        ArgumentNullException.ThrowIfNull(page);
        return (page.Navigation?.ModalStack?.Count ?? 0) > 0 ||
               (page.Navigation?.NavigationStack?.Count ?? 0) > 1;
    }

    public static async Task<bool> NavigateBackAsync(
        Page page,
        Func<Task<bool>>? confirmLeave = null)
    {
        ArgumentNullException.ThrowIfNull(page);
        if (!CanNavigateBack(page))
            return false;

        try
        {
            if (confirmLeave is not null && !await confirmLeave())
                return true; // handled; the user chose to stay

            if ((page.Navigation?.ModalStack?.Count ?? 0) > 0)
            {
                await page.Navigation.PopModalAsync();
                return true;
            }

            if ((page.Navigation?.NavigationStack?.Count ?? 0) > 1)
            {
                await page.Navigation.PopAsync();
                return true;
            }
        }
        catch (Exception exception)
        {
            AppCrashReports.Log?.Error("AndroidStoreBackNavigation", "parent back failed", exception);
        }

        return true;
    }

    public static async Task<bool> ConfirmLeaveAsync(Page page, bool hasUnsavedChanges)
    {
        return await StoreLeaveGuardPrompt.ConfirmAsync(page, hasUnsavedChanges);
    }
}
