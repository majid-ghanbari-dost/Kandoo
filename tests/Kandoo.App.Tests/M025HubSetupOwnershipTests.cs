using Xunit;

namespace Kandoo.App.Tests;

public sealed class M025HubSetupOwnershipTests
{
    [Fact]
    public void AppDefersHubRuntimeUntilItKnowsTheRootPageIsNotSetup()
    {
        var app = Read("src/Kandoo.App/App.xaml.cs");
        var constructor = app[..app.IndexOf("protected override Window CreateWindow", StringComparison.Ordinal)];

        Assert.DoesNotContain("HubRuntime.EnsureStarted();", constructor, StringComparison.Ordinal);
        Assert.Contains("if (setupWizard is null &&", app, StringComparison.Ordinal);
        Assert.Contains("KANDOO_START_PAGE", app, StringComparison.Ordinal);
        Assert.Contains("KANDOO_SKIP_HUB_AUTOSTART", app, StringComparison.Ordinal);
        Assert.Contains("setupWizard.StopHubIfNotAdopted()", app, StringComparison.Ordinal);
    }

    [Fact]
    public void SetupTransfersTheProofBearingSupervisorToHubRuntimeAfterSaving()
    {
        var setup = Read("src/Kandoo.App/SetupWizardPage.xaml.cs");
        Assert.Contains("HubRuntime.Adopt(_hubProcess);", setup, StringComparison.Ordinal);
        Assert.Contains("_hubProcess = null;", setup, StringComparison.Ordinal);
        Assert.Contains("public void StopHubIfNotAdopted()", setup, StringComparison.Ordinal);
    }

    [Fact]
    public void HubRuntimeUsesTheAdoptedSupervisorForHealthAndShutdown()
    {
        var runtime = Read("src/Kandoo.App/Logic/HubRuntime.cs");
        Assert.Contains("public static void Adopt(HubSupervisor supervisor)", runtime, StringComparison.Ordinal);
        Assert.Contains("_activeSupervisor = supervisor;", runtime, StringComparison.Ordinal);
        Assert.Contains("GetActiveSupervisor().EnsureHealthy()", runtime, StringComparison.Ordinal);
        Assert.Contains("supervisor.Stop();", runtime, StringComparison.Ordinal);
    }

    private static string Read(string path) =>
        File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(path));
}
