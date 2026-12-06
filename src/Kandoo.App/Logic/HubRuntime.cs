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
    private static bool _started;

    /// <summary>How often the watchdog re-checks the Hub while the app is open.</summary>
    public static readonly TimeSpan WatchdogInterval = TimeSpan.FromSeconds(5);

    /// <summary>
    /// How long the LAUNCH PATH waits for the Hub before the window is shown anyway. Deliberately
    /// shorter than the supervisor's full budget: a cold start is fast, and the window must not
    /// freeze for half a minute when the service is broken. The watchdog keeps trying afterwards.
    /// </summary>
    public static readonly TimeSpan LaunchPathBudget = TimeSpan.FromSeconds(6);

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

        lock (Gate)
        {
            _started = true;
        }

        try
        {
            // One attempt on the launch path, short budget; the watchdog does the patient retries.
            return HubSupervisor.Shared.EnsureStarted(
                HubConnectionResolver.LoadHubBaseUrl(),
                waitTimeout: LaunchPathBudget,
                maxAttempts: 1);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            // Technical detail goes to the log/report, never to the screen.
            Debug.WriteLine("HubRuntime.EnsureStarted failed: " + exception.Message);
            return null;
        }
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
        try
        {
            HubSupervisor.Shared.EnsureHealthy();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            // A watchdog must never take the app down; the next tick tries again.
            Debug.WriteLine("HubRuntime watchdog tick failed: " + exception.Message);
        }
    }

    /// <summary>Stops the watchdog and the Hub this app started. Called when the window closes.</summary>
    public static void Stop()
    {
        lock (Gate)
        {
            _watchdog?.Dispose();
            _watchdog = null;
        }

        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            HubSupervisor.Shared.Stop();
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            Debug.WriteLine("HubRuntime.Stop failed: " + exception.Message);
        }
    }
}
