using System.Data.Common;
using Kandoo.App;
using Xunit;

namespace Kandoo.App.Tests;

public sealed class SetupHubDataPathTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "kandoo-setup-data-" + Guid.NewGuid());

    [Fact]
    public void ResolvesInstalledDataFolderAndQuotesConnectionString()
    {
        var data = Path.Combine(_root, "owner;folder");
        var hub = Path.Combine(_root, "install", "hub");
        var database = SetupHubDataPath.Resolve(data, hub);
        Assert.Equal(Path.Combine(data, "hub.db"), database);
        var parsed = new DbConnectionStringBuilder { ConnectionString = SetupHubDataPath.ConnectionString(database) };
        Assert.Equal(database, parsed["Data Source"]);
        Assert.Equal("False", parsed["Pooling"].ToString());
        Assert.False(Directory.Exists(data));
    }

    [Fact]
    public void RefusesToSilentlyAbandonLegacyDatabase()
    {
        var hub = Path.Combine(_root, "install", "hub");
        var data = Path.Combine(_root, "data");
        Directory.CreateDirectory(hub);
        Directory.CreateDirectory(data);
        // Synthetic placeholder: this test never opens a real database.
        File.WriteAllText(Path.Combine(hub, "kandoo-hub.db"), "synthetic");
        Assert.Throws<InvalidOperationException>(() => SetupHubDataPath.Resolve(data, hub));
        File.WriteAllText(Path.Combine(data, "hub.db"), "synthetic");
        Assert.Throws<InvalidOperationException>(() => SetupHubDataPath.Resolve(data, hub));
    }

    [Fact]
    public void InstalledConfiguration_KeepsWorkingWhenTheHubFolderHasAStrayDatabase()
    {
        // M-025 CI evidence: the installer smoke runs the Hub from {install}\hub with defaults
        // (step 3), which creates kandoo-hub.db there. The app-launched Hub was then REFUSED by the
        // legacy guard — hubProcesses=0, nothing listening on any candidate port — even though the
        // installer had recorded where the owner's shop actually lives.
        var hub = Path.Combine(_root, "install", "hub");
        var data = Path.Combine(_root, "data");
        Directory.CreateDirectory(hub);
        Directory.CreateDirectory(data);
        File.WriteAllText(Path.Combine(hub, "kandoo-hub.db"), "synthetic");

        var database = SetupHubDataPath.Resolve(data, hub, configuredDataDirectory: data);

        Assert.Equal(Path.Combine(data, "hub.db"), database);
    }

    [Fact]
    public void AnUnrelatedConfiguredFolder_DoesNotDisableTheLegacyGuard()
    {
        // Only the folder the owner's shop was provisioned into relaxes the guard; a different
        // configured value must still refuse instead of silently opening an empty shop.
        var hub = Path.Combine(_root, "install", "hub");
        var data = Path.Combine(_root, "data");
        var other = Path.Combine(_root, "somewhere-else");
        Directory.CreateDirectory(hub);
        Directory.CreateDirectory(data);
        File.WriteAllText(Path.Combine(hub, "kandoo-hub.db"), "synthetic");

        Assert.Throws<InvalidOperationException>(
            () => SetupHubDataPath.Resolve(data, hub, configuredDataDirectory: other));
    }

    [Fact]
    public void RejectsRelativePaths()
    {
        Assert.Throws<ArgumentException>(() => SetupHubDataPath.Resolve("relative", _root));
        Assert.Throws<ArgumentException>(() => SetupHubDataPath.Resolve(_root, "relative"));
        Assert.Throws<ArgumentException>(() => SetupHubDataPath.ConnectionString("relative"));
    }

    [Fact]
    public void RefusesDataFolderInsideInstallDirectory()
    {
        var install = Path.Combine(_root, "install");
        var hub = Path.Combine(install, "hub");
        Assert.Throws<ArgumentException>(() => SetupHubDataPath.Resolve(Path.Combine(install, "data"), hub));
    }

    [Fact]
    public void SelfCheckUsesAnIsolatedDatabaseAndCleansItAfterStoppingHub()
    {
        var source = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/Program.cs"));
        Assert.Contains("kandoo-selfcheck-", source);
        Assert.Contains("ConnectionStrings__HubSqlite", source);
        Assert.Contains("Hub__Backup__Enabled", source);
        Assert.Contains("Directory.Delete(scratchDirectory, recursive: true)", source);
        Assert.True(source.IndexOf("StopHub(hubProcess)", StringComparison.Ordinal) <
                    source.IndexOf("Directory.Delete(scratchDirectory", StringComparison.Ordinal));
    }

    public void Dispose() { if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true); }
}
