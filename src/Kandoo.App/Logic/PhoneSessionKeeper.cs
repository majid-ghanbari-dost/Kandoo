using System.Net.Http.Json;
using System.Text.Json;

namespace Kandoo.App;

/// <summary>
/// PO 2026-12-30: a paired phone could not work again the next day. A device session is short
/// lived and the phone never asked for a new one. Pairing also gave it a device credential;
/// this trades that credential for a fresh session. A revoked device is refused by the Hub.
/// </summary>
public static class PhoneSessionKeeper
{
    public static async Task<bool> RenewAsync(
        HttpClient client,
        IPhonePairingStore pairings,
        string? localAppDataFolder = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(pairings);
        var record = pairings.Load();
        if (record is null || string.IsNullOrWhiteSpace(record.DeviceCredential))
        {
            return false;
        }

        try
        {
            var url = $"{record.HubEndpoint.TrimEnd('/')}/v1/stores/{record.StoreId:D}/devices/{record.DeviceId:D}/sessions";
            using var response = await client.PostAsJsonAsync(
                url,
                new Dictionary<string, string> { ["device_credential"] = record.DeviceCredential },
                cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return false;
            }

            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            if (!body.RootElement.TryGetProperty("session_token", out var token) ||
                string.IsNullOrWhiteSpace(token.GetString()))
            {
                return false;
            }

            var renewed = record with { SessionToken = token.GetString()! };
            pairings.Save(renewed);
            PhonePairingBridge.Publish(renewed, localAppDataFolder);
            return true;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or
            JsonException or IOException or UnauthorizedAccessException or InvalidOperationException or UriFormatException)
        {
            return false;
        }
    }
}
