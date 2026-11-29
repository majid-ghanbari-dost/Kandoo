using System.Text;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// ANY AGENT documentation contract check: verifies RUN-LOCAL.md CLI snippets
/// for Holoo C-52 discovery, C-21 extraction bridge, and C-98 demo-check match
/// the real repository project paths and mandatory PowerShell parameters.
/// </summary>
public sealed class RunLocalCommandContractTests
{
    [Fact]
    public void RunLocalMarkdown_HolooDiscovery_And_ExtractionBridge_Commands_MatchRepoScripts()
    {
        var runLocal = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("RUN-LOCAL.md"), Encoding.UTF8);

        // Step A (Holoo read-only discovery): Kandoo.HolooDiscovery is not bundled in the Windows installer;
        // RUN-LOCAL.md must use dotnet run against the real .csproj path and consent flags.
        Assert.Contains("src/Kandoo.HolooDiscovery/Kandoo.HolooDiscovery.csproj", runLocal, StringComparison.Ordinal);
        Assert.DoesNotContain("Kandoo.HolooDiscovery.exe", runLocal, StringComparison.Ordinal);
        Assert.Contains("discover --live --manager-consent-granted", runLocal, StringComparison.Ordinal);
        Assert.Contains("inspect --file", runLocal, StringComparison.Ordinal);
        Assert.True(File.Exists(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.HolooDiscovery/Kandoo.HolooDiscovery.csproj")));

        // Step B (C-21 extraction bridge): Invoke-C21ExtractionBridge.ps1 runs --no-build and requires
        // both -PythonRepository and -ArtifactPath.
        var bridgeScript = File.ReadAllText(
            P31VectorReplayTests.FindRepositoryFile("scripts/Invoke-C21ExtractionBridge.ps1"),
            Encoding.UTF8);
        Assert.Contains("[Parameter(Mandatory = $true)][string]$PythonRepository", bridgeScript, StringComparison.Ordinal);
        Assert.Contains("[Parameter(Mandatory = $true)][string]$ArtifactPath", bridgeScript, StringComparison.Ordinal);
        Assert.Contains("--no-build", bridgeScript, StringComparison.Ordinal);

        Assert.Contains("tools/Kandoo.ExtractionBridgeProbe/Kandoo.ExtractionBridgeProbe.csproj", runLocal, StringComparison.Ordinal);
        Assert.Contains("-PythonRepository", runLocal, StringComparison.Ordinal);
        Assert.Contains("-ArtifactPath", runLocal, StringComparison.Ordinal);
        Assert.True(File.Exists(P31VectorReplayTests.FindRepositoryFile("tools/Kandoo.ExtractionBridgeProbe/Kandoo.ExtractionBridgeProbe.csproj")));

        // C-98 demo-check parameter must match script definition.
        var demoCheckScript = File.ReadAllText(
            P31VectorReplayTests.FindRepositoryFile("scripts/demo-check.ps1"),
            Encoding.UTF8);
        Assert.Contains("-HubDirectory", runLocal, StringComparison.Ordinal);
        Assert.Contains("$HubDirectory", demoCheckScript, StringComparison.Ordinal);
    }
}
