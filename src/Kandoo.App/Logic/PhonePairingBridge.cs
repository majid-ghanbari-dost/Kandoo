namespace Kandoo.App;

/// <summary>
/// PO 2026-12-28 (Android screens 14-17): the phone pairing flow saved only its own record,
/// while every store page reads the connection through <see cref="HubConnectionResolver"/>.
/// A paired phone therefore asked for a code again, showed sample data and its quick actions
/// did nothing. This bridge publishes the pairing to the one place the pages read.
/// </summary>
public static class PhonePairingBridge
{
    public static void Publish(PhonePairingRecord record, string? localAppDataFolder = null)
    {
        ArgumentNullException.ThrowIfNull(record);
        new SharedTokenFile(localAppDataFolder).Save(new DeviceTokenRecord(record.SessionToken, record.StoreId));
        HubConnectionResolver.SaveHubBaseUrl(record.HubEndpoint, localAppDataFolder);
    }
}
