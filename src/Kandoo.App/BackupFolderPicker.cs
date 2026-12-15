namespace Kandoo.App;

/// <summary>One native backup-folder picker shared by Setup and Settings.</summary>
internal static class BackupFolderPicker
{
    public static async Task<string?> PickAsync()
    {
#if WINDOWS
        var window = Application.Current?.Windows.FirstOrDefault()?.Handler?.PlatformView as Microsoft.UI.Xaml.Window;
        if (window is null)
        {
            throw new InvalidOperationException("The Windows app window is not available.");
        }

        var picker = new Windows.Storage.Pickers.FolderPicker
        {
            SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.DocumentsLibrary
        };
        picker.FileTypeFilter.Add("*");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(window));
        var folder = await picker.PickSingleFolderAsync();
        return folder?.Path;
#elif ANDROID
        var uri = await AndroidBackupFolderPicker.PickAsync();
        return uri?.ToString();
#else
        await Task.CompletedTask;
        return null;
#endif
    }

    public static string GetDisplayPath(string? value)
    {
#if ANDROID
        if (AndroidBackupFolderPicker.TryParseTreeUri(value, out var uri) && uri is not null)
        {
            return AndroidBackupFolderPicker.GetFriendlyDisplayPath(uri);
        }
#endif
        return value ?? string.Empty;
    }
}
