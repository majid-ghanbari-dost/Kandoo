namespace Kandoo.App;

public partial class SetupWizardPage
{
    /// <summary>
    /// PO-05 (PO test 2026-12-11, screen 35): the backup folder had to be typed by hand. This opens
    /// the Windows folder picker and writes the chosen path into the field; the default path stays
    /// prefilled. A cancelled or failed picker leaves the field as it was.
    /// </summary>
    private async void OnBrowseBackupFolderClicked(object? sender, EventArgs e)
    {
#if WINDOWS
        try
        {
            var window = Application.Current?.Windows.FirstOrDefault()?.Handler?.PlatformView as Microsoft.UI.Xaml.Window;
            if (window is null)
            {
                ShowStatus("انتخاب پوشه ممکن نشد؛ مسیر را دستی وارد کنید.", isError: true);
                return;
            }

            var picker = new Windows.Storage.Pickers.FolderPicker
            {
                SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.DocumentsLibrary
            };
            picker.FileTypeFilter.Add("*");
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(window));

            var folder = await picker.PickSingleFolderAsync();
            if (folder is not null)
            {
                BackupPathEntry.Text = folder.Path;
                ClearFieldError(BackupPathError);
            }
        }
        catch (Exception exception) when (exception is InvalidOperationException or UnauthorizedAccessException
            or System.Runtime.InteropServices.COMException)
        {
            ShowStatus("انتخاب پوشه ممکن نشد؛ مسیر را دستی وارد کنید.", isError: true);
        }
#else
        // The setup wizard is a Windows screen; the picker button has no other platform.
        await Task.CompletedTask;
        ShowStatus("انتخاب پوشه در این دستگاه پشتیبانی نمی‌شود.", isError: true);
#endif
    }
}
