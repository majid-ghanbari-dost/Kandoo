using Microsoft.Maui.Controls;

namespace Kandoo.App;

/// <summary>Optional guard for leaving an edited form through any navigation surface.</summary>
internal interface IStoreLeaveGuard
{
    Task<bool> ConfirmLeaveAsync();
}

internal static class StoreLeaveGuardPrompt
{
    public const string Question = "تغییرات ذخیره‌نشده دارید";
    public const string Stay = "ماندن";
    public const string Leave = "خروج بدون ذخیره";

    public static async Task<bool> ConfirmAsync(Page page, bool hasUnsavedChanges)
    {
        ArgumentNullException.ThrowIfNull(page);
        if (!hasUnsavedChanges)
            return true;

        var stay = await page.DisplayAlert(
            Question,
            "اگر خارج شوید، اطلاعات واردشده ذخیره نخواهد شد.",
            Stay,
            Leave);
        return !stay;
    }
}
