# Q-PAIR-HUB-SUPERVISOR — pair review of PR #125 (`M-025`: app starts and supervises the Hub on one fixed port)

**Status: OPEN — for the PR #125 owner lane (Hub/app-lane).** Filed 2026-12-07 by C-AND-CUST
(ANY AGENT item «pair review: read the newest merged PR of another lane and file concrete
bugs»). Newest other-lane merge at review time: PR #125 (merged 2026-12-06T07:43Z,
`arena/77474262-kandoo`). The fix itself is correct and the evidence table in the PR body is
excellent; these are three concrete follow-ups found by reading `HubRuntime.cs` +
`HubSupervisor.cs` as merged on `main` (`f5b972b`).

## 1. Window-close race can orphan a Hub process (moderate)

Timeline (code as merged):

1. `App.xaml.cs:23` starts the watchdog; `window.Destroying → HubRuntime.Stop()` (`App.xaml.cs:102`).
2. A watchdog tick is in flight: `HubRuntime.Tick → HubSupervisor.EnsureHealthy` finds the Hub
   unhealthy and enters `EnsureStarted` (waiting on `_startGate`, up to the 15 s budget).
3. The window closes: `HubRuntime.Stop()` disposes the timer — **`Timer.Dispose()` does not wait
   for an in-flight callback** — then `HubSupervisor.Stop()` runs `KillOwnProcess(); _port = null`.
4. The in-flight tick continues and `TryStartOnPort` starts a **new** Hub process. Nobody stops
   it (timer disposed, app exiting), and `PersistBaseUrl` even saves the orphan's URL, so the
   next launch silently adopts it (the "adopt a listening Hub" path).

`HubSupervisor.Stop()` has no stopped/disposed flag to make a late `EnsureStarted` back off.
Fix suggestion: set a `_stopped` flag under `_gate` (checked inside the `_startGate` section
before `TryStartOnPort`), or have `HubRuntime.Stop` hold the tick from restarting (re-arm the
timer to `Timeout.Infinite` and track an in-flight flag before calling `HubSupervisor.Stop`).

## 2. Watchdog ticks overlap and pile up while the Hub is down (moderate)

`HubRuntime.StartWatchdog` creates a `System.Threading.Timer` with `period: 5s`, but a tick can
block far longer (`EnsureHealthy → EnsureStarted` with the full 15 s budget and
`MaxStartAttempts` attempts). The timer keeps firing and queues overlapping callbacks — each one
then serializes on `_startGate` and re-runs the full start sequence. On a slow machine with a
broken install the queue grows and, after recovery, drains as a burst of redundant checks.
Fix suggestion: the standard re-arm pattern (`Change(Timeout.Infinite, Timeout.Infinite)` at
tick start, re-arm in `finally`), or an `Interlocked` "tick in progress" guard.

## 3. "Never throws" contracts vs narrow catch filters (minor, hardening)

`HubRuntime.EnsureStarted` is documented "Never throws" and `Tick` says "A watchdog must never
take the app down", but both use `catch (Exception) when (exception is IOException or
UnauthorizedAccessException or InvalidOperationException or Win32Exception)`. Any other type
escaping the supervisor's likewise-narrow internal filters (e.g. `ArgumentException` from a
corrupted stored URL path, `NotSupportedException`, `SecurityException`) becomes an unhandled
exception on a thread-pool thread — which **terminates the process** on .NET. Since both call
sites are explicitly total-failure-isolated ("the next tick tries again"), `catch (Exception)`
at these two boundaries is the honest filter.
