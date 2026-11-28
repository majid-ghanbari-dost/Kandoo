using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json;

namespace Kandoo.App;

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
            ["requested_level"] = requestedLevel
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

    public static string SuggestCompanionHttpsEndpoint(string? currentBaseUrl)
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

        var lanIp = TryDetectLanIpv4Address() ?? "192.168.1.10";
        return $"https://{lanIp}:{port}";
    }

    private static string? TryDetectLanIpv4Address()
    {
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up ||
                    nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                {
                    continue;
                }

                foreach (var unicast in nic.GetIPProperties().UnicastAddresses)
                {
                    if (unicast.Address.AddressFamily == AddressFamily.InterNetwork &&
                        !IPAddress.IsLoopback(unicast.Address))
                    {
                        return unicast.Address.ToString();
                    }
                }
            }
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
