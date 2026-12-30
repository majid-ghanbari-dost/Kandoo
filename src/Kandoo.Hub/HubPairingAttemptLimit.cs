using Kandoo.Core;

namespace Kandoo.Hub;

/// <summary>
/// The printed pairing code is short, and resolving it needs no credentials. At most
/// <see cref="MaxFailures"/> wrong codes are accepted per <see cref="Window"/> for the whole
/// Hub; further attempts are answered with 429 until the window has passed.
/// </summary>
public static class HubPairingAttemptLimit
{
    public const int MaxFailures = 20;

    public static readonly TimeSpan Window = TimeSpan.FromMinutes(10);

    public static WebApplication UsePairingAttemptLimit(this WebApplication app)
    {
        app.UseOperatorNames();

        var gate = new object();
        var failures = new List<DateTimeOffset>();
        app.Use(async (context, next) =>
        {
            if (!string.Equals(context.Request.Path.Value, "/v1/pairing-grants/resolve", StringComparison.OrdinalIgnoreCase))
            {
                await next(context);
                return;
            }

            var now = context.RequestServices.GetRequiredService<IClock>().UtcNow;
            bool blocked;
            lock (gate)
            {
                failures.RemoveAll(at => now - at >= Window);
                blocked = failures.Count >= MaxFailures;
                if (!blocked)
                {
                    // Reserved before the lookup so that parallel guesses cannot pass the limit.
                    failures.Add(now);
                }
            }

            if (blocked)
            {
                context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                await context.Response.WriteAsJsonAsync(
                    new HubErrorBody("PAIRING_RATE_LIMITED", "Too many wrong pairing codes. Try again later.", "NONE"),
                    HubJson.Options);
                return;
            }

            await next(context);
            if (context.Response.StatusCode != StatusCodes.Status400BadRequest)
            {
                lock (gate)
                {
                    failures.Remove(now);
                }
            }
        });
        return app;
    }
}
