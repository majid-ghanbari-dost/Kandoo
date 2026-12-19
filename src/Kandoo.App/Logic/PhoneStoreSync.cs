using System.Net;
using System.Net.Http.Headers;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace Kandoo.App;

public sealed record StoreSyncOperation(string OperationId, string RelativePath, string JsonBody, DateTimeOffset CreatedAtUtc);
public sealed record StoreDraft(string DraftId, string JsonBody, DateTimeOffset CreatedAtUtc, string Status = "فاکتور هنوز صادر نشده");
public sealed record OutboxEntry(StoreSyncOperation Operation, string Status = "در انتظار همگام‌سازی", string? Error = null);

/// <summary>One app-facing sync boundary. A LOCAL adapter ships now; a relay adapter is deliberately not implemented.</summary>
public interface IStoreSyncTransport
{
    Task<HttpResponseMessage> SendAsync(StoreSyncOperation operation, CancellationToken cancellationToken = default);
    Task<Uri?> RediscoverAsync(PhonePairingRecord pairing, CancellationToken cancellationToken = default);
}

public interface IHubEndpointDiscovery
{
    Task<Uri?> FindStoreAsync(PhonePairingRecord pairing, CancellationToken cancellationToken = default);
}

/// <summary>Scans the phone's local IPv4 /24 networks and accepts only an endpoint authenticated to the paired store.</summary>
public sealed class LocalSubnetHubDiscovery(HttpClient httpClient) : IHubEndpointDiscovery
{
    public async Task<Uri?> FindStoreAsync(PhonePairingRecord pairing, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pairing);
        var stored = new Uri(pairing.HubEndpoint);
        var stableStoreId = Guid.TryParse(pairing.StableHubIdentity, out var parsedIdentity)
            ? parsedIdentity
            : pairing.StoreId;
        var candidates = GetCandidates(stored.Port, stored.Scheme).ToArray();
        using var gate = new SemaphoreSlim(24);
        var checks = candidates.Select(async address =>
        {
            await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                using var socket = new TcpClient(AddressFamily.InterNetwork);
                using var probeTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                probeTimeout.CancelAfter(TimeSpan.FromMilliseconds(250));
                await socket.ConnectAsync(address.Host, address.Port, probeTimeout.Token).ConfigureAwait(false);
                using var request = new HttpRequestMessage(HttpMethod.Get,
                    new Uri(address, $"/v1/stores/{stableStoreId:D}/devices"));
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", pairing.SessionToken);
                using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                    .ConfigureAwait(false);
                return response.IsSuccessStatusCode ? address : null;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or SocketException)
            {
                return null;
            }
            finally { gate.Release(); }
        }).ToArray();

        foreach (var task in checks)
        {
            var found = await task.ConfigureAwait(false);
            if (found is not null) return found;
        }
        return null;
    }

    private static IEnumerable<Uri> GetCandidates(int port, string scheme)
    {
        foreach (var network in NetworkInterface.GetAllNetworkInterfaces()
                     .Where(n => n.OperationalStatus == OperationalStatus.Up))
        {
            IPInterfaceProperties properties;
            try { properties = network.GetIPProperties(); }
            catch (NetworkInformationException) { continue; }

            foreach (var unicast in properties.UnicastAddresses.Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork))
            {
                var bytes = unicast.Address.GetAddressBytes();
                var prefix = unicast.PrefixLength;
                if (prefix > 30) continue;
                var hostBits = 32 - Math.Max(prefix, 24);
                var mask = uint.MaxValue << hostBits;
                var local = ToUInt32(bytes);
                var subnet = local & mask;
                var hostCount = (1u << hostBits) - 2;
                for (uint host = 1; host <= hostCount; host++)
                {
                    var ip = FromUInt32(subnet + host);
                    if (ip.Equals(unicast.Address) || IPAddress.IsLoopback(ip)) continue;
                    yield return new UriBuilder(scheme, ip.ToString(), port).Uri;
                }
            }
        }
    }

    private static uint ToUInt32(byte[] b) => ((uint)b[0] << 24) | ((uint)b[1] << 16) | ((uint)b[2] << 8) | b[3];
    private static IPAddress FromUInt32(uint value) => new(new[] { (byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value });
}

/// <summary>Transport A: direct phone-to-Hub HTTP on the shop LAN; no Cloud relay code is present.</summary>
public sealed class LocalHubSyncTransport(HttpClient client, IHubEndpointDiscovery discovery, IPhonePairingStore pairingStore) : IStoreSyncTransport
{
    public async Task<HttpResponseMessage> SendAsync(StoreSyncOperation operation, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(operation.OperationId) || !operation.RelativePath.StartsWith("/v1/", StringComparison.Ordinal))
            throw new ArgumentException("A Hub v1 operation is required.", nameof(operation));
        var pairing = pairingStore.Load() ?? throw new InvalidOperationException("Phone is not paired.");
        var endpoint = new Uri(pairing.HubEndpoint);
        if (!await IsReachableAsync(endpoint, pairing, cancellationToken).ConfigureAwait(false))
        {
            var discovered = await RediscoverAsync(pairing, cancellationToken).ConfigureAwait(false);
            if (discovered is null)
                throw new PhonePairingException(PairingFailureKind.HubUnavailable,
                    "کامپیوتر فروشگاه در دسترس نیست. به شبکه‌ی فروشگاه وصل شوید و دوباره تلاش کنید.");
            endpoint = discovered;
            pairingStore.Save(pairing with { HubEndpoint = endpoint.AbsoluteUri.TrimEnd('/') });
        }

        using var request = CreateRequest(endpoint, pairing, operation);
        return await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
    }

    public Task<Uri?> RediscoverAsync(PhonePairingRecord pairing, CancellationToken cancellationToken = default) =>
        discovery.FindStoreAsync(pairing, cancellationToken);

    private async Task<bool> IsReachableAsync(Uri endpoint, PhonePairingRecord pairing, CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(endpoint,
                $"/v1/stores/{pairing.StoreId:D}/devices"));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", pairing.SessionToken);
            using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { return false; }
    }

    private static HttpRequestMessage CreateRequest(Uri endpoint, PhonePairingRecord pairing, StoreSyncOperation operation)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, new Uri(endpoint, operation.RelativePath));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", pairing.SessionToken);
        request.Headers.Add("Idempotency-Key", operation.OperationId);
        request.Content = new StringContent(operation.JsonBody, Encoding.UTF8, "application/json");
        return request;
    }
}

public sealed class PhoneDraftStore(string? folderPath = null)
{
    private readonly string _path = Path.Combine(Resolve(folderPath), "kandoo.phone-drafts.v1.json");
    public IReadOnlyList<StoreDraft> Load()
    {
        try { return JsonSerializer.Deserialize<List<StoreDraft>>(File.ReadAllText(_path)) ?? []; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return []; }
    }

    public StoreDraft Save(string draftId, string jsonBody)
    {
        if (string.IsNullOrWhiteSpace(draftId) || string.IsNullOrWhiteSpace(jsonBody))
            throw new ArgumentException("Draft identity and content are required.");
        var draft = new StoreDraft(draftId, jsonBody, DateTimeOffset.UtcNow);
        var drafts = Load().Where(d => d.DraftId != draftId).Append(draft).ToList();
        PhonePairingStore.AtomicWrite(_path, JsonSerializer.Serialize(drafts));
        return draft;
    }

    private static string Resolve(string? path)
    {
        var folder = string.IsNullOrWhiteSpace(path) ? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) : path;
        Directory.CreateDirectory(folder);
        return folder;
    }
}

public sealed class PhoneOperationOutbox(string? folderPath = null)
{
    private readonly string _path = Path.Combine(Resolve(folderPath), "kandoo.phone-outbox.v1.json");
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async Task<IReadOnlyList<OutboxEntry>> LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try { return ReadEntries(); }
        finally { _gate.Release(); }
    }

    public async Task EnqueueAsync(StoreSyncOperation operation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var entries = ReadEntries();
            if (entries.All(e => e.Operation.OperationId != operation.OperationId))
                entries.Add(new OutboxEntry(operation));
            WriteEntries(entries);
        }
        finally { _gate.Release(); }
    }

    public async Task FlushAsync(IStoreSyncTransport transport, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transport);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var entries = ReadEntries();
            for (var i = 0; i < entries.Count; i++)
            {
                var current = entries[i];
                try
                {
                    using var response = await transport.SendAsync(current.Operation, cancellationToken).ConfigureAwait(false);
                    if (response.IsSuccessStatusCode) entries.RemoveAt(i--);
                    else if ((int)response.StatusCode == 409)
                        entries[i] = current with { Status = "کالا تغییر کرده، دوباره بررسی کنید", Error = "VERSION_CONFLICT" };
                    else
                        entries[i] = current with { Status = "در انتظار همگام‌سازی", Error = $"HTTP {(int)response.StatusCode}" };
                }
                catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or PhonePairingException)
                {
                    entries[i] = current with { Status = "در انتظار همگام‌سازی", Error = "HUB_UNREACHABLE" };
                }
                WriteEntries(entries);
            }
        }
        finally { _gate.Release(); }
    }

    private List<OutboxEntry> ReadEntries()
    {
        try { return JsonSerializer.Deserialize<List<OutboxEntry>>(File.ReadAllText(_path)) ?? []; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return []; }
    }

    private void WriteEntries(List<OutboxEntry> entries) =>
        PhonePairingStore.AtomicWrite(_path, JsonSerializer.Serialize(entries));

    private static string Resolve(string? path)
    {
        var folder = string.IsNullOrWhiteSpace(path) ? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) : path;
        Directory.CreateDirectory(folder);
        return folder;
    }
}
