using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// PO-05 (PO test 2026-12-11, screen 35): the backup folder is picked with the system folder
/// picker instead of being typed by hand; the default path stays prefilled. Source-pinned.
/// </summary>
public sealed class PO05BackupFolderPickerTests
{
    [Fact]
    public void SetupStep3_OffersAFolderPickerNextToThePathField()
    {
        var xaml = File.ReadAllText(Path.Combine(FindRepoRoot(), "src/Kandoo.App/SetupWizardPage.xaml"));
        Assert.Contains("x:Name=\"BrowseBackupFolderButton\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Clicked=\"OnBrowseBackupFolderClicked\"", xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"BackupPathEntry\"", xaml, StringComparison.Ordinal);
        var settings = File.ReadAllText(Path.Combine(FindRepoRoot(), "src/Kandoo.App/SettingsPage.xaml"));
        Assert.Contains("x:Name=\"ChangeBackupFolderButton\"", settings, StringComparison.Ordinal);
    }

    [Fact]
    public void SetupStep3_UsesTheWindowsFolderPickerAndKeepsTheDefaultPath()
    {
        var root = FindRepoRoot();
        var picker = File.ReadAllText(Path.Combine(root, "src/Kandoo.App/BackupFolderPicker.cs"));
        Assert.Contains("Windows.Storage.Pickers.FolderPicker", picker, StringComparison.Ordinal);
        Assert.Contains("WinRT.Interop.InitializeWithWindow.Initialize(", picker, StringComparison.Ordinal);
        Assert.Contains("AndroidBackupFolderPicker.PickAsync()", picker, StringComparison.Ordinal);

        var page = File.ReadAllText(Path.Combine(root, "src/Kandoo.App/SetupWizardPage.xaml.cs"));
        Assert.Contains("_backupDirectoryValue = Path.Combine(", page, StringComparison.Ordinal);
        Assert.Contains("BackupPathEntry.IsReadOnly = true", page, StringComparison.Ordinal);
    }

    private static string FindRepoRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "Kandoo.sln")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("Could not locate Kandoo.sln from test base directory.");
    }
}
