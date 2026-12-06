using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace Kandoo.App.Logic;

/// <summary>
/// The ONE local port the Hub listens on, plus the narrow fallback that keeps a busy port from
/// bricking the owner's installation.
/// </summary>
/// <remarks>
/// M-025 item 1 found the defect: the port used to be chosen with <c>new TcpListener(..., 0)</c>
/// (an ephemeral port, different on every launch) and written to
/// <c>%LOCALAPPDATA%\kandoo.hub-url.v1.txt</c>, but the Hub was started ONLY by the First-Run Setup
/// wizard / a test harness and never by a normal app launch. The saved URL therefore described a
/// process that had already been stopped, which is why the owner saw
/// "actively refused it (localhost:49545)" on one session and "localhost:53995" on another.
///
/// The fix is a fixed, memorable port (<see cref="Preferred"/>) so the address is stable across
/// restarts, plus a short ordered fallback for the rare case where another process already holds
/// it. The chosen port is always re-read from the saved URL, never assumed.
/// </remarks>
public static class HubPorts
{
    /// <summary>
    /// The port the Hub prefers on every launch. Deliberately fixed and outside the Windows
    /// ephemeral range (49152-65535) so it cannot collide with a short-lived client socket.
    /// </summary>
    public const int Preferred = 54573;

    /// <summary>
    /// Ordered fallback ports, used only when an earlier one is already bound. Kept adjacent to
    /// <see cref="Preferred"/> so support can reason about the whole range at once.
    /// </summary>
    public static readonly int[] CandidatePorts = { Preferred, 54574, 54575, 54576, 54577 };

    /// <summary>The base URL the app and the Hub both use for a given port.</summary>
    public static string BaseUrl(int port) =>
        FormattableString.Invariant($"http://localhost:{port}");

    /// <summary>
    /// Reads the port out of a saved Hub URL. Returns false for a missing, unparsable or
    /// non-loopback value so the caller falls back to the fixed port instead of trusting it.
    /// </summary>
    public static bool TryParseStoredPort(string? storedUrl, out int port)
    {
        port = 0;
        if (string.IsNullOrWhiteSpace(storedUrl) ||
            !Uri.TryCreate(storedUrl.Trim(), UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return false;
        }

        // A saved URL is only meaningful for THIS machine. A saved LAN or Cloud address must never
        // be mistaken for the local Hub port.
        if (!IsLoopbackHost(uri.Host))
        {
            return false;
        }

        // Uri.Port substitutes the scheme default (80/443) when the URL carries no explicit
        // port; the stored URL must name the Hub's port explicitly, so reject those.
        if (uri.IsDefaultPort || uri.Port is <= 0 or > 65535)
        {
            return false;
        }

        port = uri.Port;
        return true;
    }

    /// <summary>True when nothing is bound to <paramref name="port"/> on the loopback interface.</summary>
    public static bool IsPortFree(int port)
    {
        if (port is <= 0 or > 65535)
        {
            return false;
        }

        try
        {
            using var listener = new TcpListener(IPAddress.Loopback, port);
            listener.Start();
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
        finally
        {
            // The listener is disposed above; a bound port would have thrown.
        }
    }

    /// <summary>
    /// Returns the first free port from <paramref name="candidates"/>, or null when every candidate
    /// is taken. Never invents an ephemeral port: an unbounded choice is what caused M-025.
    /// </summary>
    public static int? SelectFreePort(IEnumerable<int>? candidates = null)
    {
        foreach (var port in candidates ?? CandidatePorts)
        {
            if (IsPortFree(port))
            {
                return port;
            }
        }

        return null;
    }

    /// <summary>
    /// True when something accepts a TCP connection on the port. Used to adopt a Hub that is
    /// already running (for example one started by the First-Run Setup and never stopped).
    /// </summary>
    public static bool IsListening(int port, int timeoutMilliseconds = 250)
    {
        if (port is <= 0 or > 65535)
        {
            return false;
        }

        TcpClient? client = null;
        try
        {
            client = new TcpClient();
            var connect = client.ConnectAsync(IPAddress.Loopback, port);
            if (!connect.Wait(timeoutMilliseconds))
            {
                // The connect is still in flight while the client goes out of scope here. Disposing
                // it faults the task with SocketException 995 — observe and dispose it in a
                // continuation so the abandoned task never surfaces as an unobserved
                // TaskScheduler exception (M-026 evidence run: the candidate-port scan spammed the
                // crash log once per timed-out candidate).
                var abandoned = client;
                client = null; // ownership moves to the continuation
                _ = connect.ContinueWith(
                    static (task, state) =>
                    {
                        _ = task.Exception; // observe: prevents UnobservedTaskException
                        (state as TcpClient)?.Dispose();
                    },
                    abandoned,
                    CancellationToken.None,
                    TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
                return false;
            }

            return client.Connected;
        }
        catch (Exception exception) when (exception is SocketException or AggregateException or ObjectDisposedException)
        {
            return false;
        }
        finally
        {
            client?.Dispose();
        }
    }

    /// <summary>
    /// Finds a port that is already serving a Hub, preferring the saved one. Returns null when no
    /// candidate answers, so the caller starts a Hub rather than talking to a dead address.
    /// </summary>
    public static int? FindListeningPort(string? storedUrl = null)
    {
        if (TryParseStoredPort(storedUrl, out var storedPort) && IsListening(storedPort))
        {
            return storedPort;
        }

        foreach (var candidate in CandidatePorts)
        {
            if (IsListening(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>Parses an explicit <c>localhost:PORT</c> / <c>127.0.0.1:PORT</c> style host string.</summary>
    public static bool IsLoopbackHost(string? host)
    {
        if (string.IsNullOrWhiteSpace(host))
        {
            return false;
        }

        if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(host, "127.0.0.1", StringComparison.Ordinal) ||
            string.Equals(host, "::1", StringComparison.Ordinal) ||
            string.Equals(host, "[::1]", StringComparison.Ordinal))
        {
            return true;
        }

        return IPAddress.TryParse(host, out var address) && IPAddress.IsLoopback(address);
    }

    /// <summary>Formatting helper so ports are never rendered with culture-specific digits.</summary>
    public static string ToInvariantString(int port) =>
        port.ToString(CultureInfo.InvariantCulture);
}
