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

    /// <summary>
    /// The guide tells the owner to run <c>--self-check</c> and to expect a <c>KANDOO_SETUP_OK</c>
    /// line, to find the demo SMS code in <c>%LOCALAPPDATA%\outbox\demo-sms.log</c>, and to find
    /// setup preferences in <c>kandoo.setup.v1.json</c>. Each of those is a literal the product
    /// controls; if a rename happens the guide silently becomes wrong and the owner is sent to a
    /// file that no longer exists. Pin them to the code.
    /// </summary>
    [Fact]
    public void RunLocalMarkdown_SelfCheck_Outbox_And_SetupConfig_Claims_MatchTheCode()
    {
        var runLocal = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("RUN-LOCAL.md"), Encoding.UTF8);

        // 1. The self-check switch and its success token.
        Assert.Contains("--self-check", runLocal, StringComparison.Ordinal);
        var program = File.ReadAllText(
            P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/Program.cs"), Encoding.UTF8);
        Assert.Contains("\"--self-check\"", program, StringComparison.Ordinal);
        Assert.Contains("KANDOO_SETUP_OK", program, StringComparison.Ordinal);
        Assert.Contains("KANDOO_SETUP_OK", runLocal, StringComparison.Ordinal);

        // 2. The demo SMS outbox path the guide prints.
        Assert.Contains("demo-sms.log", runLocal, StringComparison.Ordinal);
        var hubProgram = File.ReadAllText(
            P31VectorReplayTests.FindRepositoryFile("src/Kandoo.Hub/Program.cs"), Encoding.UTF8);
        Assert.Contains("outbox", hubProgram, StringComparison.Ordinal);
        Assert.Contains("Hub:Demo:OutboxDirectory", hubProgram, StringComparison.Ordinal);
        Assert.Contains("Hub__Demo__OutboxDirectory", runLocal, StringComparison.Ordinal);

        // 3. The setup preferences file the guide names.
        Assert.Contains("kandoo.setup.v1.json", runLocal, StringComparison.Ordinal);
        var setupConfig = File.ReadAllText(
            P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/Logic/SetupConfiguration.cs"), Encoding.UTF8);
        Assert.Contains("kandoo.setup.v1.json", setupConfig, StringComparison.Ordinal);
    }

    /// <summary>
    /// The guide's step 1 sends the owner to CI artifacts by name. A renamed artifact is a dead
    /// end for a non-developer, so the two names it prints must exist in the workflow.
    /// </summary>
    [Fact]
    public void RunLocalMarkdown_CiArtifactNames_ExistInTheWorkflow()
    {
        var runLocal = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("RUN-LOCAL.md"), Encoding.UTF8);
        var ci = File.ReadAllText(
            P31VectorReplayTests.FindRepositoryFile(".github/workflows/ci.yml"), Encoding.UTF8);

        foreach (var artifact in new[] { "kandoo-hub-c87-setup-exe", "kandoo-install-smoke" })
        {
            Assert.Contains(artifact, runLocal, StringComparison.Ordinal);
            Assert.Contains("name: " + artifact, ci, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Item 5's SMS check was once described in demo-check.ps1 as a GAP ("nothing in Kandoo.Hub
    /// constructs DemoSmsProvider"). That stopped being true when the provider was wired, and the
    /// stale sentence was then referred to C-PLAT from RUN-LOCAL.md. Both are corrected; this test
    /// stops the wrong claim coming back.
    /// </summary>
    [Fact]
    public void DemoSmsIsWiredSoTheDemoCheckCommentMustNotCallItAGap()
    {
        var store = File.ReadAllText(
            P31VectorReplayTests.FindRepositoryFile("src/Kandoo.Hub/SqliteHubStore.cs"), Encoding.UTF8);
        Assert.Contains("new DemoSmsProvider(", store, StringComparison.Ordinal);

        var operations = File.ReadAllText(
            P31VectorReplayTests.FindRepositoryFile("src/Kandoo.Hub/HubOperationService.cs"), Encoding.UTF8);
        Assert.Contains("SendDemoSms(", operations, StringComparison.Ordinal);

        var demoCheck = File.ReadAllText(
            P31VectorReplayTests.FindRepositoryFile("scripts/demo-check.ps1"), Encoding.UTF8);
        Assert.DoesNotContain("nothing in Kandoo.Hub constructs it", demoCheck, StringComparison.Ordinal);
    }
}
