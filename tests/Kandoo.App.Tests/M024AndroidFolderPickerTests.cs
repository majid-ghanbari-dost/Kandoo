using Xunit;

namespace Kandoo.App.Tests;

public sealed class M024AndroidFolderPickerTests
{
    [Fact]
    public void AndroidFolderPickerRequestsAndPersistsTreeAccess()
    {
        var source = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/Platforms/Android/AndroidBackupFolderPicker.cs"));
        var activity = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/Platforms/Android/MainActivity.cs"));
        var common = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/BackupFolderPicker.cs"));

        Assert.Contains("Intent.ActionOpenDocumentTree", source, StringComparison.Ordinal);
        Assert.Contains("GrantPersistableUriPermission", source, StringComparison.Ordinal);
        Assert.Contains("TakePersistableUriPermission", source, StringComparison.Ordinal);
        Assert.Contains("HandleActivityResult(requestCode, resultCode, data)", activity, StringComparison.Ordinal);
        Assert.Contains("AndroidBackupFolderPicker.PickAsync()", common, StringComparison.Ordinal);
    }

    [Fact]
    public void SettingsAndSetupPersistTheUriRatherThanTheFriendlyLabel()
    {
        var settings = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/SettingsPage.xaml.cs"));
        var setup = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/SetupWizardPage.xaml.cs"));
        Assert.Contains("_backupDirectoryValue", settings, StringComparison.Ordinal);
        Assert.Contains("_backupDirectoryValue", setup, StringComparison.Ordinal);
        Assert.Contains("BackupFolderPicker.GetDisplayPath", settings, StringComparison.Ordinal);
        Assert.Contains("BackupFolderPicker.GetDisplayPath", setup, StringComparison.Ordinal);
    }
}
