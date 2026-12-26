using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Kandoo.App.Logic;

namespace Kandoo.App;

/// <summary>
/// Phone-side half of the printed pairing code (M-049 Task 2, Hub route
/// <c>POST /v1/pairing-grants/resolve</c>). Before pairing the phone knows nothing but the code the
/// store owner reads off the Windows «دستگاه‌ها» page, so it asks every host of its own Wi-Fi
/// network on the Hub ports until one Kandoo Hub resolves the code to the grant. The grant is then
/// consumed with the typed code as proof (the Hub accepts the display code or the full nonce).
/// Only a Hub that answers with the Kandoo pairing contract is believed; any other host is ignored.
/// </summary>
public sealed class LanHubDisplayCodeGrantResolver(
    HttpClient httpClient,
    Func<IEnumerable<Uri>>? explicitCandidates = null) : IDisplayCodeGrantResolver
{
    private const string ResolvePath = "/v1/pairing-grants/resolve";

    public async Task<PairingCode> ResolveAsync(string displayCode, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(displayCode);
        var tcpProbe = explicitCandidates is null;
        var candidates = (explicitCandidates?.Invoke() ?? EnumerateLanCandidates()).ToArray();
        using var found = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        using var gate = new SemaphoreSlim(48);

        var probes = candidates.Select(candidate => ProbeAsync(candidate, displayCode, tcpProbe, gate, found)).ToArray();
        var results = await Task.WhenAll(probes).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        var grant = results.Select(r => r.Grant).FirstOrDefault(g => g is not null);
        if (grant is not null)
        {
            return grant;
        }

        // Prefer the most specific answer a real Hub gave.
        var failures = results.Select(r => r.Failure).Where(f => f is not null).Select(f => f!).ToArray();
        var best = failures.FirstOrDefault(f => f.Kind == PairingFailureKind.Expired)
                   ?? failures.FirstOrDefault(f => f.Kind == PairingFailureKind.Reused)
                   ?? failures.FirstOrDefault(f => f.Kind == PairingFailureKind.InvalidCode);
        if (best is not null)
        {
            throw best;
        }

        throw new PhonePairingException(PairingFailureKind.HubUnavailable,
            "کامپیوتر فروشگاه پیدا نشد. گوشی و کامپیوتر باید به یک شبکهٔ Wi‑Fi وصل باشند و کندو روی کامپیوتر باز باشد.");
    }

    private async Task<(PairingCode? Grant, PhonePairingException? Failure)> ProbeAsync(
        Uri candidate,
        string displayCode,
        bool tcpProbe,
        SemaphoreSlim gate,
        CancellationTokenSource found)
    {
        try
        {
            await gate.WaitAsync(found.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return (null, null);
        }

        try
        {
            if (tcpProbe)
            {
                using var socket = new TcpClient(AddressFamily.InterNetwork);
                using var connectTimeout = CancellationTokenSource.CreateLinkedTokenSource(found.Token);
                connectTimeout.CancelAfter(TimeSpan.FromMilliseconds(300));
                await socket.ConnectAsync(candidate.Host, candidate.Port, connectTimeout.Token).ConfigureAwait(false);
            }

            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(candidate, ResolvePath))
            {
                Content = new StringContent(
                    JsonSerializer.Serialize(new { code = displayCode }), Encoding.UTF8, "application/json")
            };
            using var response = await httpClient.SendAsync(request, found.Token).ConfigureAwait(false);
            var body = await response.Content.ReadAsStringAsync(found.Token).ConfigureAwait(false);
            var result = Interpret(candidate, response.StatusCode, body, displayCode);
            if (result.Grant is not null)
            {
                found.Cancel();
            }

            return result;
        }
        catch (Exception ex) when (ex is HttpRequestException or SocketException or OperationCanceledException
                                       or IOException or JsonException or InvalidOperationException)
        {
            return (null, null);
        }
        finally
        {
            gate.Release();
        }
    }

    internal static (PairingCode? Grant, PhonePairingException? Failure) Interpret(
        Uri candidate, HttpStatusCode status, string body, string displayCode)
    {
        switch ((int)status)
        {
            case 200:
                using (var document = JsonDocument.Parse(body))
                {
                    var root = document.RootElement;
                    if (root.ValueKind != JsonValueKind.Object ||
                        !root.TryGetProperty("status", out var state) || state.GetString() != "PAIRING_GRANT_RESOLVED" ||
                        !root.TryGetProperty("pairing_id", out var pairingId) || string.IsNullOrWhiteSpace(pairingId.GetString()) ||
                        !root.TryGetProperty("store_id", out var storeId) || !Guid.TryParse(storeId.GetString(), out var store))
                    {
                        return (null, null);
                    }

                    // The address that actually answered is the reachable one; the grant's own
                    // endpoint is the Hub's idea of its address and may be a name the phone cannot use.
                    var endpoint = candidate.GetLeftPart(UriPartial.Authority);
                    return (new PairingCode(pairingId.GetString()!, displayCode, store, endpoint), null);
                }
            case 410:
                return (null, new PhonePairingException(PairingFailureKind.Expired, "مهلت این کد تمام شده است؛ کد تازه بگیرید."));
            case 409:
                return (null, new PhonePairingException(PairingFailureKind.Reused, "این کد قبلاً استفاده شده است؛ کد تازه بگیرید."));
            case 400 when body.Contains("PAIRING_INVALID", StringComparison.Ordinal):
                return (null, new PhonePairingException(PairingFailureKind.InvalidCode, "کد جفت‌سازی درست نیست؛ دوباره از صفحهٔ «دستگاه‌ها» بخوانید."));
            default:
                return (null, null);
        }
    }

    private static IEnumerable<Uri> EnumerateLanCandidates()
    {
        foreach (var network in NetworkInterface.GetAllNetworkInterfaces()
                     .Where(n => n.OperationalStatus == OperationalStatus.Up))
        {
            IPInterfaceProperties properties;
            try { properties = network.GetIPProperties(); }
            catch (NetworkInformationException) { continue; }

            foreach (var unicast in properties.UnicastAddresses.Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork))
            {
                var prefix = unicast.PrefixLength;
                if (prefix > 30) continue;
                var hostBits = 32 - Math.Max(prefix, 24);
                var bytes = unicast.Address.GetAddressBytes();
                var local = ((uint)bytes[0] << 24) | ((uint)bytes[1] << 16) | ((uint)bytes[2] << 8) | bytes[3];
                var subnet = local & (uint.MaxValue << hostBits);
                var hostCount = (1u << hostBits) - 2;
                for (uint host = 1; host <= hostCount; host++)
                {
                    var value = subnet + host;
                    var ip = new IPAddress(new[]
                    {
                        (byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value
                    });
                    if (ip.Equals(unicast.Address) || IPAddress.IsLoopback(ip)) continue;
                    foreach (var port in HubPorts.CandidatePorts)
                    {
                        yield return new UriBuilder(Uri.UriSchemeHttp, ip.ToString(), port).Uri;
                    }
                }
            }
        }
    }
}
