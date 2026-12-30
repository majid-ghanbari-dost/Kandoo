using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Kandoo.Core;

namespace Kandoo.Hub;

/// <summary>
/// PO 2026-12-28: the owner names the new operator when creating the pairing code. The name is
/// kept in memory for the short life of the grant and becomes the device label when the phone
/// consumes the grant. A Hub restart drops it and the phone's own label is used.
/// </summary>
public static class HubOperatorNames
{
    public const int MaxLength = 40;

    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    public static WebApplication UseOperatorNames(this WebApplication app)
    {
        var gate = new object();
        var names = new Dictionary<string, (string Name, DateTimeOffset At)>(StringComparer.Ordinal);
        app.Use(async (context, next) =>
        {
            var path = context.Request.Path.Value;
            if (!HttpMethods.IsPost(context.Request.Method) || path is null)
            {
                await next(context);
                return;
            }

            if (string.Equals(path, "/v1/pairing-grants/name", StringComparison.OrdinalIgnoreCase))
            {
                var clock = context.RequestServices.GetRequiredService<IClock>();
                var access = context.RequestServices.GetRequiredService<IHubAccessStore>();
                var token = HubHttp.BearerToken(context);
                var auth = string.IsNullOrWhiteSpace(token) ? null : access.Authenticate(token, clock.UtcNow);
                if (auth is not { IsAuthenticated: true } || auth.Session!.DeviceRole != HubDeviceRole.Hub)
                {
                    await AnswerAsync(context, StatusCodes.Status401Unauthorized, "UNAUTHORIZED");
                    return;
                }

                var body = await ReadObjectAsync(context);
                var pairingId = Text(body, "pairing_id");
                var name = Text(body, "name")?.Trim();
                if (string.IsNullOrWhiteSpace(pairingId) || string.IsNullOrWhiteSpace(name) || name.Length > MaxLength)
                {
                    await AnswerAsync(context, StatusCodes.Status400BadRequest, "NAME_INVALID");
                    return;
                }

                lock (gate)
                {
                    foreach (var old in names.Where(entry => clock.UtcNow - entry.Value.At >= Lifetime)
                                 .Select(entry => entry.Key).ToList())
                    {
                        names.Remove(old);
                    }

                    names[pairingId] = (name, clock.UtcNow);
                }

                await AnswerAsync(context, StatusCodes.Status200OK, "NAME_SAVED");
                return;
            }

            if (!string.Equals(path, "/v1/pairing-grants/consume", StringComparison.OrdinalIgnoreCase))
            {
                await next(context);
                return;
            }

            using var buffered = new MemoryStream();
            await context.Request.Body.CopyToAsync(buffered);
            var bytes = buffered.ToArray();
            var request = Parse(bytes);
            var id = Text(request, "pairing_id");
            string? chosen = null;
            if (id is not null)
            {
                lock (gate)
                {
                    chosen = names.TryGetValue(id, out var entry) ? entry.Name : null;
                }
            }

            if (chosen is not null)
            {
                request!["label"] = chosen;
                bytes = Encoding.UTF8.GetBytes(request.ToJsonString());
                context.Request.ContentLength = bytes.Length;
            }

            using var replay = new MemoryStream(bytes);
            context.Request.Body = replay;
            await next(context);

            if (chosen is not null && context.Response.StatusCode < StatusCodes.Status300MultipleChoices)
            {
                lock (gate)
                {
                    names.Remove(id!);
                }
            }
        });
        return app;
    }

    private static Task AnswerAsync(HttpContext context, int statusCode, string code)
    {
        context.Response.StatusCode = statusCode;
        return context.Response.WriteAsJsonAsync(new { status = code, code }, HubJson.Options);
    }

    private static async Task<JsonObject?> ReadObjectAsync(HttpContext context)
    {
        using var buffered = new MemoryStream();
        await context.Request.Body.CopyToAsync(buffered);
        return Parse(buffered.ToArray());
    }

    private static JsonObject? Parse(byte[] bytes)
    {
        try
        {
            return JsonNode.Parse(bytes) as JsonObject;
        }
        catch (JsonException)
        {
            // The endpoint itself answers a malformed body.
            return null;
        }
    }

    private static string? Text(JsonObject? body, string property) =>
        body?[property] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
}
