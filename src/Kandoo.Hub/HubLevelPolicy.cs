namespace Kandoo.Hub;

/// <summary>
/// M-020/M-022 level policy. This helper alone does not authorize an endpoint:
/// callers must resolve the authenticated device for each request and enforce it.
/// Unknown levels are denied rather than promoted implicitly.
/// </summary>
public static class HubLevelPolicy
{
    public static bool IsManager(HubDevice? device) =>
        device is { PairingStatus: HubPairingStatus.Active } &&
        (device.DeviceRole == HubDeviceRole.Hub || device.OperatorLevel == HubOperatorLevel.Manager);

    public static bool IsOperatorOrManager(HubDevice? device) =>
        IsManager(device) || device is { DeviceRole: HubDeviceRole.Companion,
            PairingStatus: HubPairingStatus.Active, OperatorLevel: HubOperatorLevel.Operator };

    public static bool CanSell(HubDevice? device) =>
        IsOperatorOrManager(device) || device is { DeviceRole: HubDeviceRole.Companion,
            PairingStatus: HubPairingStatus.Active, OperatorLevel: HubOperatorLevel.Seller };

    public static bool CanAddLine(HubDevice? device, bool hasProduct, long? productPrice,
        long requestedPrice, long discountRials) =>
        CanSell(device) && (IsOperatorOrManager(device) ||
            (hasProduct && productPrice.HasValue && requestedPrice == productPrice.Value && discountRials == 0));
}
