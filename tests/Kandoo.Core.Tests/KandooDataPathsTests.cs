using Kandoo.Core;
using Xunit;

namespace Kandoo.Core.Tests;

/// <summary>
/// C-PLAT backlog item 2: the installer's data rules. These are the promises the Setup wizard and
/// the uninstaller make to a shop owner, so they are pinned here rather than only in the installer
/// script, where no test can reach them.
/// </summary>
public sealed class KandooDataPathsTests
{
    private static string TempRoot() =>
        Path.Combine(Path.GetTempPath(), "kandoo-data-paths", Guid.NewGuid().ToString("N"));

    [Fact]
    public void FirstRun_DefaultRoot_IsPerUserAndOutsideTheInstallFolder()
    {
        var local = TempRoot();
        var install = Path.Combine(TempRoot(), "Program Files", "Kandoo");

        var paths = KandooDataPaths.Resolve(KandooDataPaths.DefaultRoot(local), install);

        Assert.Equal(Path.Combine(local, "Kandoo"), Path.TrimEndingDirectorySeparator(paths.Root));
        Assert.False(KandooDataPaths.IsSameOrInside(paths.Root, install));
        // Per-user, not per-machine: two Windows accounts must not share one database.
        Assert.DoesNotContain(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            paths.Root,
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void DataFolderInsideInstallFolder_IsRefused()
    {
        var install = Path.Combine(TempRoot(), "Kandoo");
        var inside = Path.Combine(install, "data");

        var error = Assert.Throws<ArgumentException>(() => KandooDataPaths.Resolve(inside, install));

        // The message has to say WHY, because the Setup wizard shows it verbatim.
        Assert.Contains("outside the install folder", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void DataFolderEqualToInstallFolder_IsRefused()
    {
        var install = Path.Combine(TempRoot(), "Kandoo");
        Assert.Throws<ArgumentException>(() => KandooDataPaths.Resolve(install, install));
    }

    [Fact]
    public void SiblingFolderWithMatchingPrefix_IsNotTreatedAsInside()
    {
        // "C:\Kandoo App" must not count as inside "C:\Kandoo": a prefix test without a separator
        // check would refuse a legitimate data folder one character away.
        var install = Path.Combine(TempRoot(), "Kandoo");
        var sibling = install + " App";

        Assert.False(KandooDataPaths.IsSameOrInside(sibling, install));
        var paths = KandooDataPaths.Resolve(sibling, install);
        Assert.Equal(Path.TrimEndingDirectorySeparator(sibling), paths.Root);
    }

    [Fact]
    public void BlankRequestedRoot_FallsBackToTheDefault()
    {
        var install = Path.Combine(TempRoot(), "Kandoo");
        var paths = KandooDataPaths.Resolve("   ", install);
        Assert.Equal(
            Path.TrimEndingDirectorySeparator(KandooDataPaths.DefaultRoot()),
            paths.Root);
    }

    [Fact]
    public void Paths_AreAllUnderTheRoot()
    {
        var root = TempRoot();
        var paths = KandooDataPaths.Resolve(root, Path.Combine(TempRoot(), "Kandoo"));

        foreach (var path in new[]
                 {
                     paths.DatabasePath, paths.LogsDirectory, paths.BackupsDirectory,
                     paths.CapturesDirectory, paths.RunbookPath
                 })
        {
            Assert.True(KandooDataPaths.IsSameOrInside(path, paths.Root), path);
        }

        Assert.Equal($"Data Source={paths.DatabasePath};Pooling=False", paths.HubConnectionString);
    }

    [Fact]
    public void Probe_ReportsFirstRun_ThenExistingDatabaseAfterAWrite()
    {
        var root = TempRoot();
        var paths = KandooDataPaths.Resolve(root, Path.Combine(TempRoot(), "Kandoo"));

        var firstRun = paths.Probe();
        Assert.True(firstRun.IsFirstRun);
        Assert.False(firstRun.DatabaseExists);

        var created = paths.EnsureCreated();
        Assert.Contains(paths.Root, created);
        Assert.True(Directory.Exists(paths.BackupsDirectory));

        File.WriteAllText(paths.DatabasePath, new string('x', 2048));

        var existing = paths.Probe();
        Assert.False(existing.IsFirstRun);
        Assert.True(existing.DatabaseExists);
        Assert.Equal(2048, existing.DatabaseBytes);

        Directory.Delete(root, recursive: true);
    }

    [Fact]
    public void EnsureCreated_IsIdempotent_SoAnUpgradeChangesNothing()
    {
        var root = TempRoot();
        var paths = KandooDataPaths.Resolve(root, Path.Combine(TempRoot(), "Kandoo"));

        var first = paths.EnsureCreated();
        Assert.NotEmpty(first);
        File.WriteAllText(paths.DatabasePath, "existing-data");

        var second = paths.EnsureCreated();

        Assert.Empty(second);
        Assert.Equal("existing-data", File.ReadAllText(paths.DatabasePath));
        Directory.Delete(root, recursive: true);
    }

    [Fact]
    public void BackupFolder_CountsOnlyKandooBackups()
    {
        var root = TempRoot();
        var paths = KandooDataPaths.Resolve(root, Path.Combine(TempRoot(), "Kandoo"));
        paths.EnsureCreated();

        File.WriteAllText(Path.Combine(paths.BackupsDirectory, "kandoo-hub-20260101T000000Z.db"), "a");
        File.WriteAllText(Path.Combine(paths.BackupsDirectory, "kandoo-hub-20260102T000000Z.db"), "b");
        // An unrelated file must not be counted or, later, deleted by retention.
        File.WriteAllText(Path.Combine(paths.BackupsDirectory, "notes.txt"), "keep");

        Assert.Equal(2, paths.Probe().BackupCount);
        Directory.Delete(root, recursive: true);
    }
}
