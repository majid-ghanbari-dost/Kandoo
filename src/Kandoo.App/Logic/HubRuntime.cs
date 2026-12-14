using System.Diagnostics;
using System.Threading;

namespace Kandoo.App.Logic;

/// <summary>
/// App-wide entry point for the local Hub: starts it once at launch, keeps it alive, and stops it
/// when the app closes.
/// </summary>
/// <remarks>
/// This is the piece M-025 was missing. The Hub used to be started only by the First-Run Setup
/// wizard and the <c>--self-check</c> harness; a normal launch started nothing, so every page read a
/// saved URL that pointed at a stopped process. <see cref="HubSupervisor"/> does the work;
/// this static facade decides WHEN, and is the only place that knows the app is a Windows desktop
/// process (the Hub has no Android counterpart, so on other platforms this is a no-op).
/// </remarks>
public static class HubRuntime
{
    private static readonly object Gate = new();
    private static Timer? _watchdog;
    private static HubSupervisor _activeSupervisor = HubSupervisor.Shared;

    /// <summary>How often the watchdog re-checks the Hub while the app is open.</summary>
    public static readonly TimeSpan WatchdogInterval = TimeSpan.FromSeconds(5);

    /// <summary>
    /// How long the LAUNCH PATH waits for the Hub before the window is shown anyway.
    /// </summary>
    /// <remarks>
    /// M-025 asks for the Hub to answer within 15 s, and a cold first start (JIT, database creation
    /// on a slow disk) is the slow case — so the bound is the requirement itself, with a SINGLE
    /// attempt (the old code could spend 30 s in two attempts). A healthy Hub returns from the wait
    /// loop in about a second, so the window is not delayed in practice; only a broken install
    /// reaches the bound. The watchdog keeps retrying after the window is up.
    /// </remarks>
    public static readonly TimeSpan LaunchPathBudget = TimeSpan.FromSeconds(15);

    // True between StartWatchdog and Stop. Timer.Dispose does not wait for a queued callback, so
    // Tick re-checks this flag under Gate: a queued tick must not restart the Hub after Stop.
    private static bool _started;

    /// <summary>
    /// Starts the Hub if it is not already answering, before the first screen loads. Bounded by
    /// <see cref="LaunchPathBudget"/> and never throws: a failure must surface as the shared
    /// "سرویس کندو در دسترس نیست" card, not as a crash on the way into the UI.
    /// </summary>
    /// <returns>The live Hub base URL, or null when the service could not be started in time.</returns>
    public static string? EnsureStarted()
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        try
        {
            // One attempt on the launch path, short budget; the watchdog does the patient retries.
            var url = GetActiveSupervisor().EnsureStarted(
                HubConnectionResolver.LoadHubBaseUrl(),
                waitTimeout: LaunchPathBudget,
                maxAttempts: 1);
            if (url is not null)
            {
                // PO-09: the owner session lives one hour; take a fresh one at every launch.
                _ = Task.Run(() => OwnerSessionRenewal.RenewIfDue(force: true));
            }

            return url;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            // Technical detail goes to the log/report, never to the screen.
            Debug.WriteLine("HubRuntime.EnsureStarted failed: " + exception.Message);
            return null;
        }
    }

    /// <summary>
    /// Transfers the Hub started by First-Run Setup to the app-wide runtime. The wizard and the
    /// runtime must share the same supervisor instance so the watchdog cannot replace the Hub
    /// with a proofless second process.
    /// </summary>
    public static void Adopt(HubSupervisor supervisor)
    {
        ArgumentNullException.ThrowIfNull(supervisor);
        if (!OperatingSystem.IsWindows())
        {
            // The local Hub is a Windows process; Android must not retain a supervisor that
            // the app-wide runtime cannot monitor or stop.
            supervisor.Stop();
            return;
        }

        if (supervisor.BaseUrl is null)
            throw new InvalidOperationException("Cannot adopt a Hub supervisor that has not started.");

        lock (Gate)
        {
            _activeSupervisor = supervisor;
            if (_watchdog is null)
            {
                _started = true;
                _watchdog = new System.Threading.Timer(
                    static _ => Tick(),
                    state: null,
                    dueTime: WatchdogInterval,
                    period: WatchdogInterval);
            }
        }

        _ = Task.Run(() => OwnerSessionRenewal.RenewIfDue(force: true));
    }

    private static HubSupervisor GetActiveSupervisor()
    {
        lock (Gate) return _activeSupervisor;
    }

    /// <summary>
    /// Starts the background watchdog that restarts the Hub if it dies while the app is open
    /// (M-025 item 2: "restarts if it dies"). Idempotent.
    /// </summary>
    public static void StartWatchdog()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        lock (Gate)
        {
            if (_watchdog is not null)
            {
                return;
            }

            _started = true;
            // Fully qualified: this file also imports System.Diagnostics, which has its own Timer.
            _watchdog = new System.Threading.Timer(
                static _ => Tick(),
                state: null,
                dueTime: WatchdogInterval,
                period: WatchdogInterval);
        }
    }

    private static void Tick()
    {
        // Timer.Dispose does not wait for a queued callback. Serialize a tick with Stop so
        // no queued tick can restart the Hub after the application has closed.
        lock (Gate)
        {
            if (!_started) return;
            try
            {
                GetActiveSupervisor().EnsureHealthy();
                // PO-09: keep the saved owner session fresh while the app stays open.
                OwnerSessionRenewal.RenewIfDue();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                Debug.WriteLine("HubRuntime watchdog tick failed: " + exception.Message);
            }
        }
    }

    /// <summary>Stops the watchdog and the Hub this app started. Called when the window closes.</summary>
    public static void Stop()
    {
        lock (Gate)
        {
            _started = false;
            _watchdog?.Dispose();
            _watchdog = null;
            var supervisor = _activeSupervisor;
            _activeSupervisor = HubSupervisor.Shared;
            if (!OperatingSystem.IsWindows()) return;
            try
            {
                supervisor.Stop();
            }
            catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                Debug.WriteLine("HubRuntime.Stop failed: " + exception.Message);
            }
        }
    }
}
