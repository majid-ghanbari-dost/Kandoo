using Microsoft.AspNetCore.Http;

namespace Kandoo.Hub;

/// <summary>
/// M-020 item 1: endpoint-level permission enforcement. Every guarded endpoint
/// rejects a request whose effective level is below the required one with
/// <c>403 INSUFFICIENT_LEVEL</c>. The owner session (Hub-role device with an
/// owner user) is treated as MANAGER; an unknown or unsupported level is
/// treated as SELLER (the most restrictive), never as a bypass.
/// </summary>
public static class HubLevelGuard
{
    public static string EffectiveLevel(HubDevice? device) =>
        device is null
            ? HubOperatorLevel.Seller
            : device.DeviceRole == HubDeviceRole.Hub && device.OwnerUserId is not null
                ? HubOperatorLevel.Manager
                : HubOperatorLevel.IsSupported(device.OperatorLevel)
                    ? device.OperatorLevel!
                    : HubOperatorLevel.Seller;

    public static bool AtLeast(string level, string required) => Rank(level) >= Rank(required);

    /// <summary>Returns the 403 result when the device is below the required level, otherwise null.</summary>
    public static IResult? Reject(HubDevice? device, string required) =>
        AtLeast(EffectiveLevel(device), required) ? null : Forbidden(required);

    public static IResult Forbidden(string required) => HubHttp.Error(
        403, "INSUFFICIENT_LEVEL", $"This operation requires the {required} level or above.", "NEED_LEVEL");

    private static int Rank(string? level) => level switch
    {
        HubOperatorLevel.Manager => 3,
        HubOperatorLevel.Operator => 2,
        HubOperatorLevel.Seller => 1,
        _ => 0
    };
}
