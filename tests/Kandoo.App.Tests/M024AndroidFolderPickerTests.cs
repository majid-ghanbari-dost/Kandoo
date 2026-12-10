using Xunit;

namespace Kandoo.App.Tests;

public sealed class M024AndroidFolderPickerTests
{
    [Fact]
    public void AndroidBackupFolderUsesDocumentTreeAndPersistsUriGrant()
    {
        var picker = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(
            "src/Kandoo.App/Platforms/Android/AndroidBackupFolderPicker.cs"));
        var activity = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(
            "src/Kandoo.App/Platforms/Android/MainActivity.cs"));
        var settings = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(
            "src/Kandoo.App/SettingsPage.xaml.cs"));
        var xaml = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(
            "src/Kandoo.App/SettingsPage.xaml"));
        var more = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(
            "src/Kandoo.App/Platforms/Android/AndroidStoreMorePage.cs"));

        Assert.Contains("Intent.ActionOpenDocumentTree", picker, StringComparison.Ordinal);
        Assert.Contains("GrantPersistableUriPermission", picker, StringComparison.Ordinal);
        Assert.Contains("TakePersistableUriPermission", picker, StringComparison.Ordinal);
        Assert.Contains("HandleActivityResult(requestCode, resultCode, data)", activity, StringComparison.Ordinal);
        Assert.Contains("AndroidBackupFolderPicker.PickAsync()", settings, StringComparison.Ordinal);
        Assert.Contains("current with { BackupDirectory = treeUri.ToString() }", settings, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"ChangeBackupFolderButton\"", xaml, StringComparison.Ordinal);
        Assert.Contains("DiagnosticsCard.IsVisible = false", settings, StringComparison.Ordinal);
        Assert.Contains("SmsStatusRow.IsVisible = false", settings, StringComparison.Ordinal);
        Assert.Contains("تنظیمات فروشگاه و سرویس کندو", more, StringComparison.Ordinal);
    }
}
