using Kandoo.Core;

namespace Kandoo.Hub;

public sealed record OwnerSessionRenewRequest(string? BootstrapProof);

public static partial class HubApiFirstEndpoints
{
    /// <summary>
    /// PO-09: the owner session lasts one hour and the app never asked for a new one, so after an
    /// hour every Hub request answered 401 and no product or group could be saved. The machine-local
    /// bootstrap proof (the same secret that created the session) renews it for the store's active
    /// Hub device, without the app having to remember the random device and owner ids.
    /// </summary>
    private static void MapOwnerSessionRenewal(WebApplication app)
    {
        app.MapPost("/v1/stores/{store_id}/owner-sessions/renew", (
            Guid store_id,
            OwnerSessionRenewRequest? request,
            IConfiguration configuration,
            IHubAccessStore access,
            IClock clock) =>
        {
            var configuredProof = configuration["Hub:OwnerBootstrapProof"];
            if (string.IsNullOrWhiteSpace(configuredProof))
            {
                return HubHttp.Error(503, "OWNER_BOOTSTRAP_UNAVAILABLE", "Owner bootstrap is not configured.");
            }

            if (request is null || string.IsNullOrWhiteSpace(request.BootstrapProof) ||
                !HubToken.FixedTimeEquals(HubToken.Hash(configuredProof), HubToken.Hash(request.BootstrapProof)))
            {
                return HubHttp.Error(403, "OWNER_BOOTSTRAP_INVALID", "The owner bootstrap proof is invalid.");
            }

            var hub = access.GetDevices(store_id).FirstOrDefault(device =>
                device.DeviceRole == HubDeviceRole.Hub &&
                device.PairingStatus == HubPairingStatus.Active &&
                device.OwnerUserId is not null);
            if (hub is null)
            {
                return HubHttp.Error(404, "HUB_NOT_FOUND", "This store has no active Hub to renew.");
            }

            var now = clock.UtcNow;
            var issued = access.IssueOwnerSession(
                store_id, hub.DeviceId, hub.OwnerUserId!.Value, Guid.NewGuid().ToString("D"), now, now.AddHours(1));
            return Results.Json(new
            {
                status = "SESSION_ACTIVE",
                session_token = issued.SessionToken,
                expires_at = issued.Session.ExpiresAt
            }, HubJson.Options);
        });
    }
}
