using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Kandoo.App;

public static class DeviceLevels
{
    public const string Seller = "SELLER";
    public const string Operator = "OPERATOR";
    public const string Manager = "MANAGER";

    public static bool IsSupported(string? value) => value is Seller or Operator or Manager;

    public static string ToPersianOptionLabel(string? level) => level switch
    {
        Seller => "فروشنده: فقط فاکتور",
        Operator => "اپراتور: فاکتور و تعریف کالا",
        Manager => "مدیر: همه‌چیز",
        _ => "ثبت نشده"
    };

    public static string FromOptionIndex(int selectedIndex) => selectedIndex switch
    {
        1 => Operator,
        2 => Manager,
        _ => Seller
    };
}

public sealed record IssuedPairingGrant(
    string PairingId,
    string Nonce,
    Guid StoreId,
    Guid HubDeviceId,
    string OperatorLevel,
    string HubEndpoint,
    DateTimeOffset IssuedAt,
    DateTimeOffset ExpiresAt,
    string RawQrJson)
{
    /// <summary>
    /// The code shown on the <c>Devices.dc.html</c> Wax card. PO 2026-12-28: eight digits.
    /// Must stay identical to the Hub's <c>PairingDisplayCode.Format</c> (both are pinned to
    /// the same test vector).
    /// </summary>
    public string DisplayCode
    {
        get
        {
            if (Nonce.Length < 22)
            {
                return Nonce.Length <= 12 ? Nonce : $"{Nonce[..6]}-{Nonce[^4..]}";
            }

            var value = BinaryPrimitives.ReadUInt64BigEndian(SHA256.HashData(Encoding.UTF8.GetBytes(Nonce)));
            return (value % 100_000_000UL).ToString("D8", System.Globalization.CultureInfo.InvariantCulture);
        }
    }

}

public sealed record DeviceRow(
    Guid StoreId,
    Guid DeviceId,
    string Label,
    string Platform,
    string DeviceRole,
    string PairingStatus,
    string? OperatorLevel,
    string? OperatorName = null,
    string? OperatorMobile = null)
{
    public string DeviceIdDisplay => DeviceId.ToString("D");
    public string LevelDisplay => OperatorLevel ?? "ثبت نشده";
    // PO-12: «هاب» is a technical word; the store's own computer is called what the store calls it.
    public string PersianLevelDisplay =>
        DeviceRole == "HUB"
            ? "کامپیوتر اصلی فروشگاه (مالک)"
            : DeviceLevels.ToPersianOptionLabel(OperatorLevel);
    public string DetailsDisplay => $"{DeviceRole} · {PairingStatus} · {Platform} · {LevelDisplay}";
    public bool CanAdminister => DeviceRole == "COMPANION" && PairingStatus == "ACTIVE";
    public bool IsRevoked => PairingStatus == "REVOKED";
}

public sealed record DeviceHistoryRow(
    Guid DeviceId,
    string EventType,
    DateTimeOffset OccurredAt,
    string? Label,
    string? OperatorName,
    string? OperatorMobile,
    string? Platform);

public static class DeviceMapper
{
    public static IReadOnlyList<DeviceRow> MapArray(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException("Hub device list must be an array.");
        }

        return root.EnumerateArray().Select(Map).ToArray();
    }

    public static DeviceRow Map(JsonElement device)
    {
        if (device.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("Hub device entry must be an object.");
        }

        var role = HubApiUtilities.RequiredString(device, "device_role");
        if (role is not ("HUB" or "COMPANION"))
        {
            throw new JsonException("Hub returned an unsupported device role.");
        }

        var status = HubApiUtilities.RequiredString(device, "pairing_status");
        if (status is not ("ACTIVE" or "REVOKED"))
        {
            throw new JsonException("Hub returned an unsupported pairing status.");
        }

        string? level = null;
        if (device.TryGetProperty("operator_level", out var levelProperty) &&
            levelProperty.ValueKind != JsonValueKind.Null)
        {
            level = levelProperty.GetString();
            if (!DeviceLevels.IsSupported(level))
            {
                throw new JsonException("Hub returned an unsupported operator level.");
            }
        }

        return new DeviceRow(
            HubApiUtilities.RequiredGuid(device, "store_id"),
            HubApiUtilities.RequiredGuid(device, "device_id"),
            HubApiUtilities.RequiredString(device, "label"),
            HubApiUtilities.RequiredString(device, "platform"),
            role,
            status,
            level,
            OptionalString(device, "operator_name"),
            OptionalString(device, "operator_mobile"));
    }

    private static string? OptionalString(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
