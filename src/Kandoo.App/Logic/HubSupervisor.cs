using System.Diagnostics;
using System.Globalization;
using System.Net.Http;
using System.Threading.Channels;

namespace Kandoo.App.Logic;

/// <summary>
/// Owns the local Hub process for the lifetime of the app: starts it on ONE fixed local port,
/// waits until it answers <c>/health</c>, restarts it if it dies, and reports the saved base URL.
/// </summary>
/// <remarks>
/// <para>
/// M-025 item 1 (evidence): before this type existed, the Hub was launched only by the First-Run
/// Setup wizard (<c>SetupWizardPage.ConfigureShopAsync</c>) and by the <c>--self-check</c> harness.
/// A normal launch (<c>App.xaml.cs</c> -> <c>RoleStartPages.HomeFor</c>) started nothing, yet every
/// page read the Hub URL saved during setup. That URL pointed at the ephemeral port the WIZARD's
/// private Hub had briefly used. Closing and reopening the app, or rebooting, left the saved URL
/// pointing at nothing — hence "actively refused it (localhost:49545)", and hence the earlier
/// "localhost:53995" from a different setup run.
/// </para>
/// <para>
/// M-025 item 2 (fix): the app now starts the Hub itself, on <see cref="HubPorts.Preferred"/> with an
/// ordered fallback, waits for health, adopts an already-running Hub instead of starting a second
/// one, restarts it after a crash, and re-reads the effective URL on every launch.
/// </para>
/// <para>
/// This type is deliberately UI-free and lives in <c>Logic/</c> so it compiles into the net8.0 test
/// project. Time is injectable, and process/health behaviour is behind
/// <see cref="IHubProcessLauncher"/> / <see cref="IHubHealthProbe"/>, so the states below are tested
/// without spawning a real Hub.
/// </para>
/// </remarks>
public sealed class HubSupervisor
{
    /// <summary>Attempts per <see cref="EnsureStarted"/> call; 1 is used on the app's launch path.</summary>
    private const int MaxStartAttempts = 2;

    private readonly Func<string> _resolveHubExe;
    private readonly Func<string> _resolveDataRoot;
    private readonly IHubProcessLauncher _launcher;
    private readonly IHubHealthProbe _probe;
    private readonly Func<DateTimeOffset> _utcNow;
    private readonly Action<TimeSpan> _sleep;
    private readonly Func<string?, int?> _findListeningPort;
    private readonly Func<IReadOnlyList<int>?, int?> _selectPort;
    private readonly Action<string> _persistBaseUrl;
    private readonly object _gate = new();
    private readonly object _startGate = new();

    private IHubProcessHandle? _process;
    private int? _port;
    private string? _lastError;

    public HubSupervisor(
        Func<string> resolveHubExe,
        Func<string> resolveDataRoot,
        IHubProcessLauncher? launcher = null,
        IHubHealthProbe? probe = null,
        Func<DateTimeOffset>? utcNow = null,
        Action<TimeSpan>? sleep = null,
        Func<string?, int?>? findListeningPort = null,
        Func<IReadOnlyList<int>?, int?>? selectPort = null,
        Action<string>? persistBaseUrl = null)
    {
        _resolveHubExe = resolveHubExe ?? throw new ArgumentNullException(nameof(resolveHubExe));
        _resolveDataRoot = resolveDataRoot ?? throw new ArgumentNullException(nameof(resolveDataRoot));
        _launcher = launcher ?? new SystemHubProcessLauncher();
        _probe = probe ?? new HttpHubHealthProbe();
        _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
        _sleep = sleep ?? Thread.Sleep;
        // Injected so the supervisor's states are unit-testable without binding real sockets or
        // writing to the owner's %LOCALAPPDATA%.
        _findListeningPort = findListeningPort ?? HubPorts.FindListeningPort;
        _selectPort = selectPort ?? (candidates => HubPorts.SelectFreePort(candidates));
        _persistBaseUrl = persistBaseUrl ?? (url => HubConnectionResolver.SaveHubBaseUrl(url));
    }

    /// <summary>Process-wide instance used by the app's startup path.</summary>
    public static HubSupervisor Shared { get; } = new(
        resolveHubExe: () => HubLocator.ResolveHubExe(
            Path.GetDirectoryName(Environment.ProcessPath) ?? string.Empty),
        // M-025 consistency: the app-started Hub MUST use the folder Setup provisioned, or the
        // owner would open an empty shop. HubDataRoot reads HKLM\SOFTWARE\Kandoo\DataDirectory.
        resolveDataRoot: () => HubDataRoot.Resolve(
            installDirectory: Path.GetFullPath(
                Path.Combine(Path.GetDirectoryName(Environment.ProcessPath) ?? string.Empty, ".."))));

    /// <summary>The port the running (or most recently started) Hub uses, when known.</summary>
    public int? Port
    {
        get { lock (_gate) { return _port; } }
    }

    /// <summary>The base URL of the running Hub, when known.</summary>
    public string? BaseUrl
    {
        get
        {
            lock (_gate)
            {
                return _port is int port ? HubPorts.BaseUrl(port) : null;
            }
        }
    }

    /// <summary>True when this supervisor started (or adopted) a Hub it can still talk to.</summary>
    public bool IsRunning
    {
        get
        {
            lock (_gate)
            {
                return _process is { HasExited: false };
            }
        }
    }

    /// <summary>Last failure reason. Technical: for the copied report, never for the screen.</summary>
    public string? LastError
    {
        get { lock (_gate) { return _lastError; } }
    }

    /// <summary>
    /// Ensures a Hub answers <c>/health</c> and returns its base URL, or null when the service
    /// cannot be brought up. Never throws: a failure here must become the shared
    /// "سرویس کندو در دسترس نیست" card, not an unhandled exception on the UI thread.
    /// </summary>
    /// <param name="storedHubUrl">The URL saved by a previous run, re-read on every launch.</param>
    /// <param name="waitTimeout">How long to wait for health before giving up.</param>
    public string? EnsureStarted(
        string? storedHubUrl = null,
        TimeSpan? waitTimeout = null,
        int maxAttempts = MaxStartAttempts)
    {
        return EnsureStartedCore(storedHubUrl, waitTimeout, maxAttempts, evictListeningHub: false);
    }

    /// <summary>
    /// First-Run Setup path: the wizard must talk to a Hub that was started with the CURRENT owner
    /// bootstrap proof. The proof reaches the Hub only through its start environment
    /// (<c>Hub__OwnerBootstrapProof</c>), and an adopted Hub may carry an older proof — or none
    /// when the launch path started it before the wizard saved one. There is no way to ask a
    /// running Hub which proof it has (it is a secret), so adoption is impossible to trust here:
    /// evict whatever listens, then start fresh. The de44d5a/2a52f16 evidence runs showed the
    /// failure: 503 OWNER_BOOTSTRAP_UNAVAILABLE on the first attempt (Hub started proofless at
    /// app launch), then 403 OWNER_BOOTSTRAP_INVALID on every retry (wizard minted a new proof
    /// while the adopted Hub kept the old one) — setup could never complete.
    /// </summary>
    public string? EnsureStartedWithCurrentProof(
        string? storedHubUrl = null,
        TimeSpan? waitTimeout = null,
        int maxAttempts = MaxStartAttempts)
    {
        return EnsureStartedCore(storedHubUrl, waitTimeout, maxAttempts, evictListeningHub: true);
    }

    private string? EnsureStartedCore(
        string? storedHubUrl,
        TimeSpan? waitTimeout,
        int maxAttempts,
        bool evictListeningHub)
    {
        var timeout = waitTimeout ?? TimeSpan.FromSeconds(15);
        var attempts = Math.Max(1, maxAttempts);

        // The watchdog and a user action can both ask for a start at the same time. Serialize them
        // so two Hubs are never launched for the same installation (the defect this fix removes).
        lock (_startGate)
        {
            // 1. Adopt a Hub that is already listening (started by the setup wizard, or a previous
            //    launch that outlived the window). Never start a second one on the same port.
            var listening = _findListeningPort(storedHubUrl);
            if (listening is int existingPort)
            {
                // A port that is BOUND may belong to a Hub that is still warming up (this CI run
                // proved it: /health answered nothing yet, the saved URL had not been written, and
                // killing it looked like "the app never started the Hub"). Wait for health first and
                // only treat it as stale once it stays unhealthy for the whole budget.
                if (!evictListeningHub && WaitForHealth(HubPorts.BaseUrl(existingPort), timeout))
                {
                    lock (_gate)
                    {
                        _port = existingPort;
                        _lastError = null;
                    }

                    PersistBaseUrl(HubPorts.BaseUrl(existingPort));
                    return HubPorts.BaseUrl(existingPort);
                }

                // Not ours to trust: stop it so the fixed port can be reused (stability first).
                StopStale(existingPort);
            }

            for (var attempt = 1; attempt <= attempts; attempt++)
            {
                // 2. Pick the fixed port (the fallback list only moves when a candidate is taken by
                //    something that is not a Kandoo Hub).
                var port = _selectPort(null);

                if (port is null)
                {
                    lock (_gate)
                    {
                        _lastError = "No candidate Hub port is free: " +
                            string.Join(", ", HubPorts.CandidatePorts);
                    }

                    return null;
                }

                var started = TryStartOnPort(port.Value, timeout);
                if (started is not null)
                {
                    lock (_gate)
                    {
                        _port = port.Value;
                        _lastError = null;
                    }

                    PersistBaseUrl(started);
                    return started;
                }

                // 3. Retry: a start can lose the race between IsPortFree and Start, or the previous
                //    process may still have been exiting. Clear our own handle before retrying.
                KillOwnProcess();
            }

            return null;
        }
    }

    /// <summary>
    /// Re-ensures the Hub is alive. Called before a user action and when a request fails, so a
    /// crashed Hub is restarted without asking the owner to reopen the app.
    /// </summary>
    public string? EnsureHealthy()
    {
        lock (_gate)
        {
            if (_port is int port && _process is { HasExited: false } &&
                _probe.IsHealthy(HubPorts.BaseUrl(port)))
            {
                return HubPorts.BaseUrl(port);
            }
        }

        // A watchdog/retry call is already off the UI thread, so it may use the full budget.
        return EnsureStarted(HubConnectionResolver.LoadHubBaseUrl());
    }

    /// <summary>Stops the Hub this supervisor started. Best-effort; safe to call repeatedly.</summary>
    public void Stop()
    {
        // A concurrent start must finish before shutdown kills its process; otherwise a
        // late start could outlive the app after Stop has already returned.
        lock (_startGate)
        {
            lock (_gate)
            {
                KillOwnProcess();
                _port = null;
            }
        }
    }

    private string? TryStartOnPort(int port, TimeSpan timeout)
    {
        var baseUrl = HubPorts.BaseUrl(port);
        string hubExe;
        string dataRoot;
        try
        {
            hubExe = _resolveHubExe();
            dataRoot = _resolveDataRoot();
        }
        catch (Exception exception) when (exception is FileNotFoundException or IOException or UnauthorizedAccessException)
        {
            lock (_gate)
            {
                _lastError = "Hub executable not found: " + exception.Message;
            }

            return null;
        }

        var hubDirectory = Path.GetDirectoryName(hubExe) ?? string.Empty;
        string databasePath;
        try
        {
            // Same rule the First-Run Setup applies: never silently open a different database than
            // the one the owner's shop lives in.
            // The configured folder (when the installer recorded one) proves the shop is not a
            // stray kandoo-hub.db in the Hub folder; see SetupHubDataPath.Resolve.
            databasePath = SetupHubDataPath.Resolve(
                dataRoot,
                hubDirectory,
                configuredDataDirectory: HubDataRoot.ReadConfiguredDirectory());
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            lock (_gate)
            {
                _lastError = "Hub data folder is unusable: " + exception.Message;
            }

            return null;
        }

        var environment = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["ASPNETCORE_URLS"] = baseUrl,
            ["ConnectionStrings__HubSqlite"] = SetupHubDataPath.ConnectionString(databasePath),
            // M-025 item 5: the Hub writes kandoo-YYYY-MM-DD.log here.
            ["Hub__LogDirectory"] = Path.Combine(dataRoot, "logs"),
        };

        var bootstrapProof = TryReadBootstrapProof();
        if (!string.IsNullOrWhiteSpace(bootstrapProof))
        {
            environment["Hub__OwnerBootstrapProof"] = bootstrapProof!;
        }

        // PM 2026-12-26 (phone pairing): by default the Hub listens on this computer only. Once the owner
        // has issued a phone pairing code (HubLanAccess), a Kestrel endpoint from configuration — which
        // takes precedence over ASPNETCORE_URLS — also listens on the store network, on the same port.
        // Windows asks the owner once to allow the app on the private network.
        if (HubLanAccess.IsEnabled())
        {
            environment["Kestrel__Endpoints__Lan__Url"] = FormattableString.Invariant($"http://0.0.0.0:{port}");
        }

        IHubProcessHandle handle;
        try
        {
            handle = _launcher.Start(hubExe, hubDirectory, environment);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            lock (_gate)
            {
                _lastError = "Hub process start failed: " + exception.Message;
            }

            return null;
        }

        lock (_gate)
        {
            _process = handle;
        }

        var deadline = _utcNow() + timeout;
        var graceUsed = false;
        while (true)
        {
            if (handle.HasExited)
            {
                lock (_gate)
                {
                    _lastError = FormattableString.Invariant(
                        $"Hub exited with code {handle.ExitCode} before answering /health on port {port}.");
                }

                return null;
            }

            if (_probe.IsHealthy(baseUrl))
            {
                return baseUrl;
            }

            if (_utcNow() >= deadline)
            {
                if (graceUsed)
                {
                    break;
                }

                // Cold first boot on a slow machine (AV scan, JIT, database creation) can outlast
                // the caller's budget. A LIVE, still-warming process earns one grace extension:
                // killing it and restarting from zero is how the Hub never finishes booting.
                graceUsed = true;
                deadline = _utcNow() + timeout;
            }

            _sleep(TimeSpan.FromMilliseconds(250));
        }

        lock (_gate)
        {
            _lastError = FormattableString.Invariant(
                $"Hub did not answer /health within {timeout.TotalSeconds.ToString("0", CultureInfo.InvariantCulture)} s on port {port}.");
        }

        return null;
    }

    /// <summary>Waits for an already-bound port to answer /health. Used before adopting or evicting.</summary>
    private bool WaitForHealth(string baseUrl, TimeSpan timeout)
    {
        var deadline = _utcNow() + timeout;
        while (_utcNow() < deadline)
        {
            if (_probe.IsHealthy(baseUrl))
            {
                return true;
            }

            _sleep(TimeSpan.FromMilliseconds(250));
        }

        return _probe.IsHealthy(baseUrl);
    }

    /// <summary>
    /// The owner bootstrap proof must outlive an app restart, because the session issued during
    /// First-Run Setup is bound to it. It is kept next to the Hub URL, owner-private.
    /// </summary>
    private static string? TryReadBootstrapProof()
    {
        try
        {
            var path = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                HubConnectionResolver.HubBootstrapProofFileName);
            return File.Exists(path) ? File.ReadAllText(path).Trim() : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private void PersistBaseUrl(string baseUrl)
    {
        try
        {
            _persistBaseUrl(baseUrl);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            // A failure to persist is not fatal: this session keeps using the live URL.
        }
    }

    /// <summary>Stops a Hub holding <paramref name="port"/> that this supervisor did not start.</summary>
    private bool StopStale(int port)
    {
        try
        {
            foreach (var process in Process.GetProcessesByName("Kandoo.Hub"))
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                    process.WaitForExit(5_000);
                }
                catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
                {
                    // Already gone or not ours to kill.
                }
                finally
                {
                    process.Dispose();
                }
            }

            return HubPorts.IsPortFree(port);
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    private void KillOwnProcess()
    {
        if (_process is null)
        {
            return;
        }

        try
        {
            if (!_process.HasExited)
            {
                _process.Kill();
                _process.WaitForExit(5_000);
            }
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
        {
            // Best-effort: a process that already exited needs no killing.
        }
        finally
        {
            _process.Dispose();
            _process = null;
        }
    }
}

/// <summary>A running Hub process, abstracted so the supervisor is testable without spawning one.</summary>
public interface IHubProcessHandle : IDisposable
{
    bool HasExited { get; }
    int ExitCode { get; }
    void Kill();
    bool WaitForExit(int milliseconds);
}

/// <summary>Starts Hub processes. The real implementation launches Kandoo.Hub.exe.</summary>
public interface IHubProcessLauncher
{
    IHubProcessHandle Start(string fileName, string workingDirectory, IReadOnlyDictionary<string, string> environment);
}

/// <summary>Checks whether a Hub answers <c>/health</c>.</summary>
public interface IHubHealthProbe
{
    bool IsHealthy(string baseUrl);
}

/// <summary>Real launcher: a hidden child with asynchronously drained diagnostic output.</summary>
public sealed class SystemHubProcessLauncher : IHubProcessLauncher
{
    public IHubProcessHandle Start(string fileName, string workingDirectory, IReadOnlyDictionary<string, string> environment)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            // Both pipes must always be drained asynchronously, even if logging fails.
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        foreach (var pair in environment)
        {
            startInfo.EnvironmentVariables[pair.Key] = pair.Value;
        }

        var process = new Process { StartInfo = startInfo };
        // Bounded, nonblocking producer: disk stalls must never block either pipe or startup.
        var lines = Channel.CreateBounded<string>(new BoundedChannelOptions(1024)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true
        });
        var endedStreams = 0;
        void Capture(string stream, string? text)
        {
            if (text is null)
            {
                if (Interlocked.Increment(ref endedStreams) == 2) lines.Writer.TryComplete();
                return;
            }
            // Bound both per-line memory and the resulting 200-line file size.
            if (text.Length > 1024) text = text[..1024];
            lines.Writer.TryWrite($"[{stream}] {text}");
        }
        process.OutputDataReceived += (_, args) => Capture("stdout", args.Data);
        process.ErrorDataReceived += (_, args) => Capture("stderr", args.Data);
        if (!process.Start()) throw new InvalidOperationException("Kandoo.Hub.exe could not be started.");
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        environment.TryGetValue("Hub__LogDirectory", out var logDirectory);
        _ = Task.Run(() => WriteChildLogAsync(lines.Reader, logDirectory));
        return new SystemHubProcessHandle(process);
    }

    // File operations run only on this background consumer, never on a process pipe callback.
    private static async Task WriteChildLogAsync(ChannelReader<string> reader, string? logDirectory)
    {
        var tail = new Queue<string>();
        var day = string.Empty;
        await foreach (var line in reader.ReadAllAsync())
        {
            try
            {
                var currentDay = DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
                if (day != currentDay) { day = currentDay; tail.Clear(); }
                tail.Enqueue(line);
                while (tail.Count > 200) tail.Dequeue();
                var folder = string.IsNullOrWhiteSpace(logDirectory)
                    ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Kandoo", "logs")
                    : logDirectory;
                Directory.CreateDirectory(folder);
                File.WriteAllLines(Path.Combine(folder, "hub-child-stderr-" + day + ".log"), tail);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Security.SecurityException)
            {
                // Diagnostics must never stop draining the child's pipes.
            }
        }
    }

    private sealed class SystemHubProcessHandle : IHubProcessHandle
    {
        private readonly Process _process;

        public SystemHubProcessHandle(Process process) => _process = process;

        public bool HasExited => _process.HasExited;

        public int ExitCode => _process.ExitCode;

        public void Kill() => _process.Kill(entireProcessTree: true);

        public bool WaitForExit(int milliseconds) => _process.WaitForExit(milliseconds);

        public void Dispose() => _process.Dispose();
    }
}

/// <summary>Real probe: one short GET against the Hub health route.</summary>
public sealed class HttpHubHealthProbe : IHubHealthProbe
{
    private readonly HttpClient _http;

    public HttpHubHealthProbe(HttpClient? http = null)
    {
        _http = http ?? new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
    }

    public bool IsHealthy(string baseUrl)
    {
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            return false;
        }

        try
        {
            using var response = _http.GetAsync(baseUrl.TrimEnd('/') + "/health")
                .GetAwaiter()
                .GetResult();
            return response.IsSuccessStatusCode;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or InvalidOperationException or UriFormatException)
        {
            return false;
        }
    }
}
