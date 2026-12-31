using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json;

namespace Kandoo.App;

public sealed record DeviceDisconnectOutcome(
    string Status,
    int LocksReleased);

public sealed class HubDeviceAdministrationDataSource
{
    private readonly HttpClient _client;
    private readonly HubConnectionSettings _settings;
    private readonly string _baseUrl;

    public HubDeviceAdministrationDataSource(HttpClient client, HubConnectionSettings settings)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _baseUrl = HubApiUtilities.ValidatedBaseUrl(settings);
        if (string.IsNullOrWhiteSpace(settings.SessionToken))
        {
            throw new ArgumentException("A Hub owner session token is required.", nameof(settings));
        }
    }

    public async Task<IReadOnlyList<DeviceRow>> ListAsync(CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get, $"{_baseUrl}/v1/stores/{_settings.StoreId:D}/devices");
        HubApiUtilities.Authorize(request, _settings);
        using var response = await _client.SendAsync(
            request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw Error(response, body);
        }

        using var document = JsonDocument.Parse(body);
        return DeviceMapper.MapArray(document.RootElement);
    }

    public async Task<IssuedPairingGrant> IssuePairingGrantAsync(
        Guid hubDeviceId,
        string hubLanHttpsEndpoint,
        string requestedLevel,
        string? operatorName = null,
        string? operatorMobile = null,
        CancellationToken cancellationToken = default)
    {
        if (hubDeviceId == Guid.Empty)
        {
            throw new ArgumentException("Active Hub device ID is required.", nameof(hubDeviceId));
        }

        if (!DeviceLevels.IsSupported(requestedLevel))
        {
            throw new ArgumentException("A supported companion operator level is required.", nameof(requestedLevel));
        }

        if (!Uri.TryCreate(hubLanHttpsEndpoint?.Trim(), UriKind.Absolute, out var endpointUri) ||
            endpointUri.Scheme != Uri.UriSchemeHttps ||
            endpointUri.IsLoopback)
        {
            throw new ArgumentException(
                "نشانی LAN هاب برای گوشی باید با https:// و آی‌پی شبکه محلی (غیر از localhost) باشد.",
                nameof(hubLanHttpsEndpoint));
        }

        var normalizedEndpoint = endpointUri.AbsoluteUri.TrimEnd('/');
        var payload = new Dictionary<string, object?>
        {
            ["hub_device_id"] = hubDeviceId,
            ["hub_endpoint"] = normalizedEndpoint,
            ["requested_device_role"] = "COMPANION",
            ["requested_level"] = requestedLevel,
            ["operator_name"] = operatorName,
            ["operator_mobile"] = operatorMobile
        };

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"{_baseUrl}/v1/stores/{_settings.StoreId:D}/pairing-grants");
        HubApiUtilities.Authorize(request, _settings);
        request.Content = HubApiUtilities.JsonBody(payload);
        using var response = await _client.SendAsync(
            request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw Error(response, body);
        }

        using var document = JsonDocument.Parse(body);
        return ParsePairingGrantResponse(document.RootElement);
    }

    public async Task<IReadOnlyList<DeviceHistoryRow>> ListHistoryAsync(CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get, $"{_baseUrl}/v1/stores/{_settings.StoreId:D}/device-history?limit=100");
        HubApiUtilities.Authorize(request, _settings);
        using var response = await _client.SendAsync(
            request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        var root = await HubApiUtilities.ReadResponseAsync(response, cancellationToken);
        if (!root.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException("Hub device history response must contain an items array.");
        }

        return items.EnumerateArray().Select(item => new DeviceHistoryRow(
            HubApiUtilities.RequiredGuid(item, "device_id"),
            HubApiUtilities.RequiredString(item, "event_type"),
            DateTimeOffset.Parse(HubApiUtilities.RequiredString(item, "occurred_at"), CultureInfo.InvariantCulture),
            OptionalString(item, "label"),
            OptionalString(item, "operator_name"),
            OptionalString(item, "operator_mobile"),
            OptionalString(item, "platform"))).ToArray();
    }

    private static string? OptionalString(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    public async Task<DeviceRow> ChangeLevelAsync(
        Guid deviceId,
        string operatorLevel,
        CancellationToken cancellationToken = default)
    {
        if (deviceId == Guid.Empty || !DeviceLevels.IsSupported(operatorLevel))
        {
            throw new ArgumentException("A companion device and supported operator level are required.");
        }

        using var request = new HttpRequestMessage(
            HttpMethod.Patch,
            $"{_baseUrl}/v1/stores/{_settings.StoreId:D}/devices/{deviceId:D}/level");
        HubApiUtilities.Authorize(request, _settings);
        request.Content = HubApiUtilities.JsonBody(new { operator_level = operatorLevel });
        using var response = await _client.SendAsync(
            request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        var root = await HubApiUtilities.ReadResponseAsync(response, cancellationToken);
        if (HubApiUtilities.RequiredString(root, "status") != "DEVICE_LEVEL_CHANGED" ||
            !root.TryGetProperty("device", out var device))
        {
            throw new JsonException("Hub returned an unsupported level-change result.");
        }

        return DeviceMapper.Map(device);
    }

    public async Task RevokeAsync(Guid deviceId, CancellationToken cancellationToken = default)
    {
        if (deviceId == Guid.Empty)
        {
            throw new ArgumentException("A companion device ID is required.", nameof(deviceId));
        }

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"{_baseUrl}/v1/stores/{_settings.StoreId:D}/devices/{deviceId:D}/revoke");
        HubApiUtilities.Authorize(request, _settings);
        request.Content = HubApiUtilities.JsonBody(new { });
        using var response = await _client.SendAsync(
            request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        var root = await HubApiUtilities.ReadResponseAsync(response, cancellationToken);
        if (HubApiUtilities.RequiredString(root, "status") != "DEVICE_REVOKED")
        {
            throw new JsonException("Hub returned an unsupported revoke result.");
        }
    }

    /// <summary>
    /// Terminates active Hub sessions for a companion device and releases any invoice draft locks
    /// it holds without revoking its device pairing (<c>POST /v1/stores/{store_id}/devices/{device_id}/disconnect</c>).
    /// </summary>
    public async Task<DeviceDisconnectOutcome> DisconnectAsync(
        Guid deviceId,
        CancellationToken cancellationToken = default)
    {
        if (deviceId == Guid.Empty)
        {
            throw new ArgumentException("A companion device ID is required.", nameof(deviceId));
        }

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"{_baseUrl}/v1/stores/{_settings.StoreId:D}/devices/{deviceId:D}/disconnect");
        HubApiUtilities.Authorize(request, _settings);
        request.Content = HubApiUtilities.JsonBody(new { });
        using var response = await _client.SendAsync(
            request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        var root = await HubApiUtilities.ReadResponseAsync(response, cancellationToken);
        var status = HubApiUtilities.RequiredString(root, "status");
        if (status != "DISCONNECTED")
        {
            throw new JsonException("Hub returned an unsupported disconnect result.");
        }

        var locksReleased = 0;
        if (root.TryGetProperty("locks_released", out var locksEl) &&
            locksEl.ValueKind == JsonValueKind.Number &&
            locksEl.TryGetInt32(out var parsedLocks) &&
            parsedLocks >= 0)
        {
            locksReleased = parsedLocks;
        }

        return new DeviceDisconnectOutcome(status, locksReleased);
    }

    public static IssuedPairingGrant ParsePairingGrantResponse(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object ||
            HubApiUtilities.RequiredString(root, "status") != "PAIRING_QR_ISSUED" ||
            !root.TryGetProperty("qr", out var qr) ||
            qr.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("Hub pairing grant response must contain PAIRING_QR_ISSUED and qr object.");
        }

        var rawQr = qr.GetRawText();
        var parsed = PairingCodeParser.Parse(rawQr);
        var hubDeviceId = HubApiUtilities.RequiredGuid(qr, "hub_device_id");
        var level = HubApiUtilities.RequiredString(qr, "operator_level");
        var issuedAt = DateTimeOffset.Parse(
            HubApiUtilities.RequiredString(qr, "issued_at"),
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind);
        var expiresAt = DateTimeOffset.Parse(
            HubApiUtilities.RequiredString(qr, "expires_at"),
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind);

        return new IssuedPairingGrant(
            parsed.PairingId,
            parsed.Nonce,
            parsed.StoreId,
            hubDeviceId,
            level,
            parsed.HubEndpoint,
            issuedAt,
            expiresAt,
            rawQr);
    }

    public static string SuggestCompanionHttpsEndpoint(
        string? currentBaseUrl,
        IEnumerable<LanAdapterCandidate>? candidatesOverride = null)
    {
        int port = 8443;
        if (!string.IsNullOrWhiteSpace(currentBaseUrl) &&
            Uri.TryCreate(currentBaseUrl.Trim(), UriKind.Absolute, out var uri))
        {
            if (uri.Scheme == Uri.UriSchemeHttps && !uri.IsLoopback)
            {
                return uri.AbsoluteUri.TrimEnd('/');
            }

            if (!uri.IsDefaultPort)
            {
                port = uri.Port;
            }
        }

        var lanIp = (candidatesOverride is not null
                        ? SelectPreferredLanIpv4Address(candidatesOverride)
                        : TryDetectLanIpv4Address())
                    ?? "192.168.1.10";
        return $"https://{lanIp}:{port}";
    }

    public static string? SelectPreferredLanIpv4Address(IEnumerable<LanAdapterCandidate> candidates)
    {
        ArgumentNullException.ThrowIfNull(candidates);

        string? bestIp = null;
        byte[]? bestOctets = null;
        var bestScore = int.MinValue;
        var bestIsWireless = false;

        foreach (var candidate in candidates)
        {
            if (candidate.InterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
            {
                continue;
            }

            if (!IPAddress.TryParse(candidate.IpAddress?.Trim(), out var ip) ||
                ip.AddressFamily != AddressFamily.InterNetwork ||
                IPAddress.IsLoopback(ip) ||
                ip.Equals(IPAddress.Any) ||
                ip.Equals(IPAddress.Broadcast))
            {
                continue;
            }

            var octets = ip.GetAddressBytes();
            // Exclude APIPA link-local (169.254.0.0/16) and multicast/reserved (224.0.0.0/4+).
            if ((octets[0] == 169 && octets[1] == 254) || octets[0] >= 224 || octets[0] == 0)
            {
                continue;
            }

            var score = 0;
            if (candidate.HasIpv4Gateway)
            {
                score += 100;
            }

            if (IsPrivateRfc1918(octets))
            {
                score += 40;
                if (octets[0] == 192 && octets[1] == 168)
                {
                    score += 10;
                }
            }

            if (candidate.InterfaceType is NetworkInterfaceType.Wireless80211 or
                NetworkInterfaceType.Ethernet or
                NetworkInterfaceType.GigabitEthernet or
                NetworkInterfaceType.FastEthernetT)
            {
                score += 25;
            }

            if (LooksLikeVirtualOrVpnAdapter(candidate.Name, candidate.Description))
            {
                score -= 80;
            }

            var isWireless = candidate.InterfaceType == NetworkInterfaceType.Wireless80211;
            if (IsBetterLanCandidate(score, isWireless, octets, bestScore, bestIsWireless, bestOctets))
            {
                bestScore = score;
                bestIsWireless = isWireless;
                bestOctets = octets;
                bestIp = ip.ToString();
            }
        }

        return bestIp;
    }

    private static bool IsBetterLanCandidate(
        int score,
        bool isWireless,
        byte[] octets,
        int bestScore,
        bool bestIsWireless,
        byte[]? bestOctets)
    {
        if (bestOctets is null || score != bestScore)
        {
            return score > bestScore;
        }

        // Companion phones connect over Wi-Fi; prefer Wireless80211 when scores tie.
        if (isWireless != bestIsWireless)
        {
            return isWireless;
        }

        // Break remaining ties deterministically by numerically lowest IPv4 octets.
        for (var i = 0; i < octets.Length && i < bestOctets.Length; i++)
        {
            if (octets[i] != bestOctets[i])
            {
                return octets[i] < bestOctets[i];
            }
        }

        return false;
    }

    private static bool IsPrivateRfc1918(byte[] octets) =>
        octets[0] == 10 ||
        (octets[0] == 172 && octets[1] >= 16 && octets[1] <= 31) ||
        (octets[0] == 192 && octets[1] == 168);

    private static bool LooksLikeVirtualOrVpnAdapter(string? name, string? description)
    {
        var combined = $"{name} {description}";
        string[] markers =
        {
            "vEthernet",
            "WSL",
            "Hyper-V",
            "Docker",
            "VMware",
            "VirtualBox",
            "Tailscale",
            "ZeroTier",
            "WireGuard",
            "TAP-Windows",
            "Loopback"
        };

        foreach (var marker in markers)
        {
            if (combined.Contains(marker, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static string? TryDetectLanIpv4Address()
    {
        try
        {
            var candidates = new List<LanAdapterCandidate>();
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up ||
                    nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                {
                    continue;
                }

                var ipProps = nic.GetIPProperties();
                var hasIpv4Gateway = ipProps.GatewayAddresses.Any(gw =>
                    gw.Address.AddressFamily == AddressFamily.InterNetwork &&
                    !gw.Address.Equals(IPAddress.Any));

                foreach (var unicast in ipProps.UnicastAddresses)
                {
                    if (unicast.Address.AddressFamily == AddressFamily.InterNetwork &&
                        !IPAddress.IsLoopback(unicast.Address))
                    {
                        candidates.Add(new LanAdapterCandidate(
                            unicast.Address.ToString(),
                            nic.NetworkInterfaceType,
                            hasIpv4Gateway,
                            nic.Name ?? string.Empty,
                            nic.Description ?? string.Empty));
                    }
                }
            }

            return SelectPreferredLanIpv4Address(candidates);
        }
        catch (Exception)
        {
            // Best-effort network interface inspection; operator can edit URL directly.
        }

        return null;
    }

    private static InvalidOperationException Error(
        HttpResponseMessage response,
        string body)
    {
        string? code = null;
        try
        {
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.ValueKind == JsonValueKind.Object &&
                document.RootElement.TryGetProperty("code", out var errorCode))
            {
                code = errorCode.GetString();
            }
        }
        catch (JsonException)
        {
            // Preserve the HTTP failure when an intermediary returns non-JSON.
        }

        return new InvalidOperationException(
            $"Hub device request failed with HTTP {(int)response.StatusCode}" +
            (string.IsNullOrWhiteSpace(code) ? "." : $" ({code})."));
    }
}

public sealed record LanAdapterCandidate(
    string IpAddress,
    NetworkInterfaceType InterfaceType,
    bool HasIpv4Gateway,
    string Name = "",
    string Description = "");

