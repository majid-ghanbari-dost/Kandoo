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
