using System.IO;
using System.Text.Json;

namespace Kandoo.App;

/// <summary>
/// Shared token file for C-81: a single, machine-local file that holds the
/// active Hub device/session token so every Stage-A page can read it without
/// passing constructor parameters through the navigation stack.
///
/// The file lives in the app's local data folder and is named
/// `kandoo.device-token.v1.json`. It contains only the opaque bearer token
/// plus the store ID it was issued for. No credentials are guessed or read
/// from elsewhere; the token is written only after a successful Hub pairing
/// or restore activation.
/// </summary>
public sealed class SharedTokenFile
{
    private readonly string _path;
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        WriteIndented = false,
    };

    public SharedTokenFile(string? folderPath = null)
    {
        folderPath ??= Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData);
        Directory.CreateDirectory(folderPath);
        _path = Path.Combine(folderPath, "kandoo.device-token.v1.json");
    }

    public DeviceTokenRecord? Load()
    {
        if (!File.Exists(_path))
            return null;

        try
        {
            var json = File.ReadAllText(_path);
            var record = JsonSerializer.Deserialize<DeviceTokenRecord>(json, _jsonOptions);
            if (record is not null &&
                !string.IsNullOrWhiteSpace(record.Token) &&
                record.StoreId != Guid.Empty)
            {
                return record;
            }
        }
        catch (JsonException) { }
        catch (UnauthorizedAccessException) { }
        catch (IOException) { }

        return null;
    }

    public void Save(DeviceTokenRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        if (string.IsNullOrWhiteSpace(record.Token))
            throw new ArgumentException("Token is required.", nameof(record.Token));
        if (record.StoreId == Guid.Empty)
            throw new ArgumentException("Store ID is required.", nameof(record.StoreId));

        var json = JsonSerializer.Serialize(record, _jsonOptions);
        File.WriteAllText(_path, json);
    }

    public void Clear()
    {
        try
        {
            if (File.Exists(_path))
                File.Delete(_path);
        }
        catch (UnauthorizedAccessException) { }
        catch (IOException) { }
    }
}

/// <summary>Record persisted to the shared token file.</summary>
/// <remarks>
/// DEF-10 (M-025 item 1): the Hub session token lives for ONE HOUR and the Hub only renews it for the
/// same hub-device/owner pair, so the record must also carry the identity the renewal needs. Both new
/// values are optional: a file written by an older build still loads, and renewal then reports
/// "not configured" instead of guessing.
/// </remarks>
public sealed record DeviceTokenRecord(
    string Token,
    Guid StoreId,
    Guid HubDeviceId = default,
    Guid OwnerUserId = default)
{
    /// <summary>True when this record carries everything a session renewal needs.</summary>
    public bool CanRenewSession =>
        StoreId != Guid.Empty && HubDeviceId != Guid.Empty && OwnerUserId != Guid.Empty;
}
