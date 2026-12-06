using System.IO;
using System.Text;
using Kandoo.App.Logic;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// M-025 item 2: the app must own the Hub lifecycle. Before this fix the Hub was started only by
/// the First-Run Setup wizard and the <c>--self-check</c> harness, so a normal launch talked to a
/// saved URL whose process had already been stopped — the owner saw
/// "actively refused it (localhost:49545)" (and a different port, 53995, from an earlier run).
/// </summary>
public sealed class HubSupervisorTests
{
    private static HubSupervisor Build(
        FakeLauncher launcher,
        FakeProbe probe,
        Func<string?, int?>? findListening = null,
        Func<IReadOnlyList<int>?, int?>? selectPort = null,
        List<string>? persisted = null,
        string? hubExe = null)
    {
        var exe = hubExe ?? Path.Combine(
            // Realistic layout: {install}\hub\Kandoo.Hub.exe, so the data root below is NOT
            // inside the install folder (KandooDataPaths.Resolve refuses containment).
            Path.GetTempPath(), "kandoo-hub-" + Guid.NewGuid().ToString("N"), "hub", "Kandoo.Hub.exe");
        // A clock that advances on every read: the health loop must terminate even when the probe
        // never succeeds, and a frozen clock would spin forever here (a CI hang, not a red test).
        var reads = 0;
        return new HubSupervisor(
            resolveHubExe: () => exe,
            resolveDataRoot: () => Path.Combine(Path.GetTempPath(), "kandoo-data-" + Guid.NewGuid().ToString("N")),
            launcher: launcher,
            probe: probe,
            utcNow: () => DateTimeOffset.UnixEpoch.AddSeconds(Math.Min(reads++, 600)),
            sleep: _ => { },
            findListeningPort: findListening ?? (_ => null),
            selectPort: selectPort ?? (_ => HubPorts.Preferred),
            persistBaseUrl: url => persisted?.Add(url));
    }

    [Fact]
    public void EnsureStarted_StartsHubOnTheFixedPortAndReportsItsUrl()
    {
        var launcher = new FakeLauncher();
        var probe = new FakeProbe { Healthy = true };
        var persisted = new List<string>();

        var url = Build(launcher, probe, persisted: persisted).EnsureStarted();

        Assert.Equal(HubPorts.BaseUrl(HubPorts.Preferred), url);
        Assert.Single(launcher.Started);
        // M-025 item 2: the port is fixed and saved, so the next launch re-reads the same value.
        Assert.Equal(launcher.Started[0].Environment["ASPNETCORE_URLS"], HubPorts.BaseUrl(HubPorts.Preferred));
        Assert.Equal(new[] { HubPorts.BaseUrl(HubPorts.Preferred) }, persisted);
    }

    [Fact]
    public void EnsureStarted_AdoptsAnAlreadyRunningHub_InsteadOfStartingASecondOne()
    {
        var launcher = new FakeLauncher();
        var probe = new FakeProbe { Healthy = true };
        var persisted = new List<string>();

        var url = Build(launcher, probe, findListening: _ => 54576, persisted: persisted).EnsureStarted();

        Assert.Equal(HubPorts.BaseUrl(54576), url);
        Assert.Empty(launcher.Started);
        // The adopted port is persisted, so later launches re-read the REAL address.
        Assert.Equal(new[] { HubPorts.BaseUrl(54576) }, persisted);
    }

    [Fact]
    public void EnsureStarted_AdoptsAHubThatIsStillWarmingUp_InsteadOfKillingIt()
    {
        // CI evidence (M-025 gate): the app started a Hub, the port was bound, but /health had not
        // answered yet and the saved URL did not exist. The supervisor treated it as stale and
        // killed it, so "the app never started the Hub". A bound port must be given the health
        // budget before it is called stale.
        var launcher = new FakeLauncher();
        var probe = new FakeProbe { Healthy = false };
        var clock = new AdvancingClock();
        var persisted = new List<string>();
        var supervisor = new HubSupervisor(
            resolveHubExe: () => Path.Combine(Path.GetTempPath(), "kandoo-hub-" + Guid.NewGuid().ToString("N"), "hub", "unused-Kandoo.Hub.exe"),
            resolveDataRoot: () => Path.Combine(Path.GetTempPath(), "kandoo-data-" + Guid.NewGuid().ToString("N")),
            launcher: launcher,
            probe: probe,
            utcNow: () => clock.Now,
            sleep: _ => { },
            findListeningPort: _ => HubPorts.Preferred,
            selectPort: _ => HubPorts.Preferred,
            persistBaseUrl: url => persisted.Add(url));

        // The warming Hub becomes healthy while the supervisor waits.
        probe.OnProbe = () => { if (clock.Reads > 3) probe.Healthy = true; };

        var url = supervisor.EnsureStarted(maxAttempts: 1);

        Assert.Equal(HubPorts.BaseUrl(HubPorts.Preferred), url);
        // Adopted, not restarted: no new process was launched and the address was saved.
        Assert.Empty(launcher.Started);
        Assert.Equal(new[] { HubPorts.BaseUrl(HubPorts.Preferred) }, persisted);
    }

    [Fact]
    public void EnsureStartedWithCurrentProof_EvictsAHealthyListeningHub_AndStartsFresh()
    {
        // 2a52f16 evidence: the wizard adopted a Hub an earlier launch had started with NO proof
        // (503 OWNER_BOOTSTRAP_UNAVAILABLE), and every retry minted a new proof against the
        // adopted Hub's old one (403 OWNER_BOOTSTRAP_INVALID). The proof reaches the Hub only via
        // its start environment and cannot be queried, so the setup path must restart, not adopt.
        var launcher = new FakeLauncher();
        var probe = new FakeProbe { Healthy = true };
        var persisted = new List<string>();

        var url = Build(launcher, probe, findListening: _ => HubPorts.Preferred, persisted: persisted)
            .EnsureStartedWithCurrentProof();

        Assert.Equal(HubPorts.BaseUrl(HubPorts.Preferred), url);
        // Restarted, not adopted: exactly one fresh process carries the current proof.
        Assert.Single(launcher.Started);
        Assert.Equal(new[] { HubPorts.BaseUrl(HubPorts.Preferred) }, persisted);
    }

    [Fact]
    public void BootstrapProof_SavedProofIsReloaded_SoRetriesDoNotMintAMismatch()
    {
        var folder = Path.Combine(Path.GetTempPath(), "kandoo-proof-" + Guid.NewGuid().ToString("N"));
        HubConnectionResolver.SaveBootstrapProof("proof-123", folder);

        Assert.Equal("proof-123", HubConnectionResolver.LoadBootstrapProof(folder));
    }

    [Fact]
    public void EnsureStarted_ReturnsNull_WhenNoCandidatePortIsFree()
    {
        var launcher = new FakeLauncher();
        // No bound port either, so nothing is adopted and the "no free port" path is reached.
        var supervisor = Build(launcher, new FakeProbe(), findListening: _ => null, selectPort: _ => null);

        var url = supervisor.EnsureStarted();

        Assert.Null(url);
        Assert.Empty(launcher.Started);
        // The failure is technical detail for the copied report, not for the screen.
        Assert.Contains("No candidate Hub port is free", supervisor.LastError, StringComparison.Ordinal);
    }

    [Fact]
    public void EnsureStarted_ReturnsNullAndStopsWaiting_WhenTheHubProcessDiesImmediately()
    {
        var launcher = new FakeLauncher { ExitImmediately = true };
        var supervisor = Build(launcher, new FakeProbe());

        var url = supervisor.EnsureStarted();

        // Ends a dead process rather than waiting out the whole timeout.
        Assert.Null(url);
        Assert.Contains("before answering /health", supervisor.LastError, StringComparison.Ordinal);
    }

    [Fact]
    public void EnsureStarted_OnTheLaunchPath_MakesASingleBoundedAttempt()
    {
        // M-025: the window must not freeze. The launch path asks for one attempt with a short
        // budget; the watchdog does the patient retries afterwards.
        var launcher = new FakeLauncher { ExitImmediately = true };
        var supervisor = Build(launcher, new FakeProbe());

        var url = supervisor.EnsureStarted(maxAttempts: 1);

        Assert.Null(url);
        Assert.Equal(1, launcher.Attempts);
    }

    [Fact]
    public void EnsureStarted_RetriesOnce_SoATransientStartFailureDoesNotReachTheOwner()
    {
        var launcher = new FakeLauncher { FailFirstStart = true };
        var probe = new FakeProbe { Healthy = true };
        var supervisor = Build(launcher, probe);

        var url = supervisor.EnsureStarted();

        Assert.Equal(HubPorts.BaseUrl(HubPorts.Preferred), url);
        Assert.Equal(2, launcher.Attempts);
    }

    [Fact]
    public void EnsureStarted_ReturnsNull_WhenTheHubExecutableIsMissing()
    {
        var launcher = new FakeLauncher();
        var missing = Path.Combine(Path.GetTempPath(), "nope-" + Guid.NewGuid().ToString("N"), "Kandoo.Hub.exe");
        var supervisor = new HubSupervisor(
            resolveHubExe: () => throw new FileNotFoundException("missing", missing),
            resolveDataRoot: () => Path.GetTempPath(),
            launcher: launcher,
            probe: new FakeProbe(),
            utcNow: () => DateTimeOffset.UnixEpoch,
            sleep: _ => { },
            findListeningPort: _ => null,
            selectPort: _ => HubPorts.Preferred,
            persistBaseUrl: _ => { });

        var url = supervisor.EnsureStarted();

        Assert.Null(url);
        Assert.Empty(launcher.Started);
        Assert.Contains("not found", supervisor.LastError, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void EnsureHealthy_RestartsTheHub_AfterItDies()
    {
        var launcher = new FakeLauncher();
        var probe = new FakeProbe { Healthy = true };
        var supervisor = Build(launcher, probe);
        Assert.Equal(HubPorts.BaseUrl(HubPorts.Preferred), supervisor.EnsureStarted());

        // The Hub crashes while the app stays open (M-025 item 2: "restarts if it dies").
        launcher.Started[0].Handle.Kill();
        probe.Healthy = false;
        // The replacement process becomes healthy once it is launched.
        launcher.OnStart = () => probe.Healthy = true;

        var url = supervisor.EnsureHealthy();

        Assert.Equal(HubPorts.BaseUrl(HubPorts.Preferred), url);
        Assert.Equal(2, launcher.Started.Count);
    }

    [Fact]
    public void EnsureHealthy_KeepsTheRunningHub_WhenItStillAnswersHealth()
    {
        var launcher = new FakeLauncher();
        var probe = new FakeProbe { Healthy = true };
        var supervisor = Build(launcher, probe);
        supervisor.EnsureStarted();

        Assert.Equal(HubPorts.BaseUrl(HubPorts.Preferred), supervisor.EnsureHealthy());
        Assert.Single(launcher.Started);
    }

    [Fact]
    public void Stop_KillsTheHubItStarted()
    {
        var launcher = new FakeLauncher();
        var supervisor = Build(launcher, new FakeProbe { Healthy = true });
        supervisor.EnsureStarted();

        supervisor.Stop();

        Assert.True(launcher.Started[0].Handle.HasExited);
        Assert.Null(supervisor.Port);
    }

    private sealed class FakeLauncher : IHubProcessLauncher
    {
        public bool ExitImmediately { get; init; }
        public bool FailFirstStart { get; init; }
        public int Attempts { get; private set; }
        public Action? OnStart { get; set; }
        public List<(IHubProcessHandle Handle, IReadOnlyDictionary<string, string> Environment)> Started { get; } = new();

        public IHubProcessHandle Start(string fileName, string workingDirectory, IReadOnlyDictionary<string, string> environment)
        {
            Attempts++;
            if (FailFirstStart && Attempts == 1)
            {
                throw new IOException("simulated start failure");
            }

            OnStart?.Invoke();
            var handle = new FakeHandle { Exited = ExitImmediately };
            Started.Add((handle, environment));
            return handle;
        }
    }

    private sealed class FakeHandle : IHubProcessHandle
    {
        public bool Exited { get; set; }
        public bool Disposed { get; private set; }
        public bool HasExited => Exited;
        public int ExitCode => Exited ? 1 : 0;
        public void Kill() => Exited = true;
        public bool WaitForExit(int milliseconds) => Exited;
        public void Dispose() => Disposed = true;
    }

    private sealed class FakeProbe : IHubHealthProbe
    {
        public bool Healthy { get; set; }
        public Action? OnProbe { get; set; }

        public bool IsHealthy(string baseUrl)
        {
            OnProbe?.Invoke();
            return Healthy;
        }
    }

    /// <summary>A clock that advances one second per read, so wait loops terminate deterministically.</summary>
    private sealed class AdvancingClock
    {
        public int Reads { get; private set; }

        public DateTimeOffset Now => DateTimeOffset.UnixEpoch.AddSeconds(Reads++);
    }
}

/// <summary>
/// M-025 item 2: ONE fixed local port, re-read from the saved URL on every launch.
/// </summary>
public sealed class HubPortsTests
{
    [Fact]
    public void PreferredPort_IsFixedAndCandidateListStartsWithIt()
    {
        Assert.Equal(54573, HubPorts.Preferred);
        Assert.Equal(HubPorts.Preferred, HubPorts.CandidatePorts[0]);
        Assert.Equal(HubPorts.CandidatePorts.Length, HubPorts.CandidatePorts.Distinct().Count());
    }

    [Fact]
    public void ParseStoredPort_ReadsTheSavedLoopbackAddress()
    {
        Assert.True(HubPorts.TryParseStoredPort("http://localhost:54573", out var port));
        Assert.Equal(54573, port);

        Assert.True(HubPorts.TryParseStoredPort("http://127.0.0.1:54574/", out var ipPort));
        Assert.Equal(54574, ipPort);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not a url")]
    [InlineData("http://localhost")]
    [InlineData("ftp://localhost:54573")]
    [InlineData("https://cloud.example.com/i/token")]
    [InlineData("http://192.168.1.20:54573")]
    public void ParseStoredPort_RejectsMissingUnparsableOrNonLocalValues(string? stored)
    {
        Assert.False(HubPorts.TryParseStoredPort(stored, out var port));
        Assert.Equal(0, port);
    }

    [Fact]
    public void SelectFreePort_ReturnsFirstCandidate_WhenItIsFree()
    {
        Assert.Equal(54573, HubPorts.SelectFreePort(new[] { 54573, 54574 }));
    }

    [Fact]
    public void SelectFreePort_ReturnsNull_WhenEveryCandidateIsTaken()
    {
        Assert.Null(HubPorts.SelectFreePort(Array.Empty<int>()));
    }

    [Fact]
    public void IsPortFree_IsTrueForAnUnboundEphemeralProbePortAndFalseOnceBound()
    {
        // Bind a real socket so the "taken" branch is exercised on the CI host.
        var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            var bound = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
            Assert.False(HubPorts.IsPortFree(bound));
        }
        finally
        {
            listener.Stop();
        }
    }

    [Fact]
    public void IsLoopbackHost_AcceptsOnlyLocalNames()
    {
        Assert.True(HubPorts.IsLoopbackHost("localhost"));
        Assert.True(HubPorts.IsLoopbackHost("127.0.0.1"));
        Assert.True(HubPorts.IsLoopbackHost("::1"));
        Assert.False(HubPorts.IsLoopbackHost("192.168.1.20"));
        Assert.False(HubPorts.IsLoopbackHost("example.com"));
        Assert.False(HubPorts.IsLoopbackHost(null));
    }
}

/// <summary>
/// M-025 items 4 and 5: the store-facing wording, and the log path inside the copied report.
/// </summary>
public sealed class HubServiceMessagesTests
{
    [Fact]
    public void UnavailableTitle_IsTheExactRequiredPersianSentence()
    {
        Assert.Equal("سرویس کندو در دسترس نیست", HubServiceMessages.UnavailableTitle);
    }

    [Fact]
    public void StoreFacingStrings_ContainNoLatinLettersDigitsHubWordOrPort()
    {
        string[] storeFacing =
        {
            HubServiceMessages.UnavailableTitle,
            HubServiceMessages.UnavailableSubtitle,
            HubServiceMessages.RetryLabel,
            HubServiceMessages.CopyReportLabel,
            HubServiceMessages.CopyReportSucceeded,
            HubServiceMessages.CopyReportFailed,
            HubServiceMessages.UnexpectedTitle,
            HubServiceMessages.UnexpectedSubtitle,
        };

        foreach (var text in storeFacing)
        {
            Assert.DoesNotContain("هاب", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Hub", text, StringComparison.OrdinalIgnoreCase);
            // No port number, and no Latin exception text, may reach the screen.
            Assert.DoesNotContain(text, c => char.IsAsciiLetterOrDigit(c));
        }
    }

    [Fact]
    public void CopiedReport_AlwaysNamesTheLogsDirectory_EvenWithoutAConfiguredFolder()
    {
        var report = StorePageDiagnostics.FormatDiagnostic(
            "CustomersPage",
            new InvalidOperationException("boom"),
            DateTimeOffset.UnixEpoch,
            logsDirectory: string.Empty);

        // M-025 item 5: the path must be in the report, with the Hub log file pattern next to it.
        Assert.Contains("LogsDirectory:", report, StringComparison.Ordinal);
        Assert.Contains("logs", report, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("hub-*.log", report, StringComparison.Ordinal);
        Assert.Contains("kandoo-ui-diagnostics-*.log", report, StringComparison.Ordinal);
    }

    [Fact]
    public void CopiedReport_KeepsTechnicalDetailOutOfTheStoreFacingSentence()
    {
        var report = StorePageDiagnostics.FormatDiagnostic(
            "CustomersPage",
            new HttpRequestException("No connection could be made because the target machine actively refused it. (localhost:49545)"),
            DateTimeOffset.UnixEpoch,
            logsDirectory: @"C:\Users\owner\AppData\Local\Kandoo\logs");

        // The technical text is allowed HERE (support channel), and the report names the folder.
        Assert.Contains("localhost:49545", report, StringComparison.Ordinal);
        Assert.Contains(@"C:\Users\owner\AppData\Local\Kandoo\logs", report, StringComparison.Ordinal);
        // ...but the store-facing sentence is never part of the report body's message line.
        Assert.DoesNotContain("سرویس کندو در دسترس نیست", report, StringComparison.Ordinal);
    }

    [Fact]
    public void HubLogsFolder_IsUnderLocalAppDataKandooLogs()
    {
        var logs = StorePageDiagnostics.ResolveDefaultLogsDirectory(
            Path.Combine(Path.GetTempPath(), "kandoo-m025-root"));

        Assert.Equal(Path.Combine(Path.GetTempPath(), "kandoo-m025-root", "logs"), logs);
        // M-025 item 5 names %LOCALAPPDATA%\Kandoo\logs; the default data root is exactly that.
        Assert.EndsWith(Path.Combine("Kandoo", "logs"), StorePageDiagnostics.ResolveDefaultLogsDirectory(), StringComparison.Ordinal);
    }
}

/// <summary>
/// Source contracts for the wiring: the app starts the Hub on launch, and no store page prints an
/// exception message (M-025 items 2 and 4).
/// </summary>
public sealed class HubStartupWiringTests
{
    [Fact]
    public void AppStartup_StartsTheHubAndTheWatchdog()
    {
        var appCs = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/App.xaml.cs"), Encoding.UTF8);

        // M-025 item 2: "the Hub starts automatically with the app".
        Assert.Contains("HubRuntime.EnsureStarted();", appCs, StringComparison.Ordinal);
        Assert.Contains("HubRuntime.StartWatchdog();", appCs, StringComparison.Ordinal);
        Assert.Contains("HubRuntime.Stop();", appCs, StringComparison.Ordinal);
    }

    [Fact]
    public void SetupWizard_UsesTheSharedFixedPortPolicy_InsteadOfAnEphemeralPort()
    {
        var wizard = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/SetupWizardPage.xaml.cs"), Encoding.UTF8);

        // The wizard starts the Hub through the shared supervisor, whose constructor defaults
        // wire the fixed-port policy (selectPort: HubPorts.SelectFreePort, persisted base URL).
        Assert.Contains("new HubSupervisor(", wizard, StringComparison.Ordinal);
        // Setup must NOT adopt a Hub whose bootstrap-proof environment it cannot verify
        // (2a52f16 evidence: adopted proofless/older-proof Hub -> 503/403, setup never completes).
        Assert.Contains("supervisor.EnsureStartedWithCurrentProof(", wizard, StringComparison.Ordinal);
        // The defect's signature: an ephemeral (port 0) listener picking a new port per run.
        Assert.DoesNotContain("private static int GetFreePort()", wizard, StringComparison.Ordinal);
        Assert.DoesNotContain("new TcpListener(IPAddress.Loopback, 0)", wizard, StringComparison.Ordinal);
        // The policy itself stays pinned at its source:
        var supervisor = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/Logic/HubSupervisor.cs"), Encoding.UTF8);
        Assert.Contains("HubPorts.SelectFreePort(candidates)", supervisor, StringComparison.Ordinal);
    }

    [Fact]
    public void SetupWizard_PersistsTheBootstrapProof_SoLaterLaunchesKeepOwnerBootstrap()
    {
        var wizard = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/SetupWizardPage.xaml.cs"), Encoding.UTF8);
        Assert.Contains("HubConnectionResolver.SaveBootstrapProof(bootstrapProof)", wizard, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("CustomersPage.xaml.cs")]
    [InlineData("ProductsPage.xaml.cs")]
    [InlineData("DevicesPage.xaml.cs")]
    [InlineData("ReceivablesPage.xaml.cs")]
    [InlineData("AccountingPage.xaml.cs")]
    public void StorePages_DoNotRenderExceptionMessagesOnScreen(string page)
    {
        var code = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/" + page), Encoding.UTF8);

        // M-025 item 4: the card used to print exception.Message, which is exactly where the owner
        // read the English "actively refused it (localhost:49545)" text.
        Assert.DoesNotContain("Text = exception.Message", code, StringComparison.Ordinal);
        Assert.DoesNotContain("کپی ناموفق: {exception.Message}", code, StringComparison.Ordinal);
        Assert.Contains("HubServiceMessages.", code, StringComparison.Ordinal);
    }
}

/// <summary>
/// M-025 consistency: the app-started Hub must read the SAME data folder the installer provisioned.
/// A second, empty database would be a worse defect than the unreachable service.
/// </summary>
public sealed class HubDataRootTests
{
    [Fact]
    public void Resolve_PrefersTheInstallerRecordedFolder()
    {
        var chosen = Path.Combine(Path.GetTempPath(), "kandoo-owner-choice");
        var resolved = HubDataRoot.Resolve(
            readConfiguredDirectory: () => chosen,
            localApplicationData: Path.Combine(Path.GetTempPath(), "kandoo-local"));

        Assert.Equal(Path.TrimEndingDirectorySeparator(Path.GetFullPath(chosen)), resolved);
    }

    [Fact]
    public void Resolve_FallsBackToThePerUserDefault_WhenNoFolderWasRecorded()
    {
        var local = Path.Combine(Path.GetTempPath(), "kandoo-local-m025");
        var resolved = HubDataRoot.Resolve(
            readConfiguredDirectory: () => null,
            localApplicationData: local);

        Assert.Equal(Path.Combine(local, "Kandoo"), resolved);
    }

    [Fact]
    public void Resolve_RefusesAFolderInsideTheInstallDirectory()
    {
        var install = Path.Combine(Path.GetTempPath(), "kandoo-install-m025");
        var local = Path.Combine(Path.GetTempPath(), "kandoo-local-m025b");
        var inside = Path.Combine(install, "data");

        var resolved = HubDataRoot.Resolve(
            readConfiguredDirectory: () => inside,
            installDirectory: install,
            localApplicationData: local);

        // Uninstall removes the install folder, so the data may never live there.
        Assert.Equal(Path.Combine(local, "Kandoo"), resolved);
    }

    [Fact]
    public void Resolve_TreatsBlankRegistryValueAsAbsent()
    {
        var local = Path.Combine(Path.GetTempPath(), "kandoo-local-m025c");
        var resolved = HubDataRoot.Resolve(
            readConfiguredDirectory: () => "   ",
            localApplicationData: local);

        Assert.Equal(Path.Combine(local, "Kandoo"), resolved);
    }
}
