namespace Kandoo.App;

public partial class SetupWizardPage
{
    private string _backupDirectoryValue = string.Empty;

    /// <summary>
    /// Opens the native platform folder picker. The actual path/URI is kept separately from its
    /// human-readable label so Android content:// grants are never mistaken for filesystem paths.
    /// </summary>
    private async void OnBrowseBackupFolderClicked(object? sender, EventArgs e)
    {
        try
        {
            var selected = await BackupFolderPicker.PickAsync();
            if (string.IsNullOrWhiteSpace(selected))
            {
                return;
            }

            _backupDirectoryValue = selected;
            BackupPathEntry.Text = BackupFolderPicker.GetDisplayPath(selected);
            ClearFieldError(BackupPathError);
        }
        catch (Exception exception)
        {
            ShowStatus("انتخاب پوشهٔ پشتیبان انجام نشد؛ دوباره تلاش کنید.", isError: true);
            AppCrashReports.Log?.Error("Setup", "backup folder picker failed", exception);
        }
    }
}
