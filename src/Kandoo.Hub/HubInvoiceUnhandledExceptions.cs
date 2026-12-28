using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;

namespace Kandoo.Hub;

/// <summary>
/// M-047 (Task 2): an unhandled exception inside an invoice endpoint must not surface as
/// ASP.NET's bare 500 with an EMPTY body — the Windows app rendered exactly that as
/// <c>Hub draft creation failed with HTTP 500: .</c> and the Hub log carried nothing but
/// <c>HOST_STARTED</c>. After this wiring the exception is (a) written to the Hub operational
/// log as a single redacted line (exception type, message, first stack frames) and (b) answered
/// to the client as a JSON error body with the stable code <c>UNHANDLED_ERROR</c> — never a
/// stack trace, never an empty body.
/// </summary>
/// <remarks>
/// Scope is deliberately the invoice routes only; every other endpoint keeps its existing
/// behaviour. Registered in <c>Program.cs</c> right after <c>builder.Build()</c>.
/// </remarks>
public static class HubInvoiceUnhandledExceptions
{
    /// <summary>Stable code returned to clients for an unhandled invoice-endpoint exception.</summary>
    public const string StableCode = "UNHANDLED_ERROR";

    /// <summary>Single-line operational-log event marker for the invoice-endpoint crash class.</summary>
    public const string LogEvent = "INVOICE_UNHANDLED";

    private const int MaxEventLength = 1800;
    private const int MaxStackLines = 4;

    /// <summary>
    /// Wraps the pipeline so an unhandled exception from an invoice route is logged and answered
    /// with a JSON <c>UNHANDLED_ERROR</c> body. Errors in the log write itself never mask the
    /// response.
    /// </summary>
    public static WebApplication UseInvoiceUnhandledExceptionHandler(this WebApplication app)
    {
        // PO 2026-12-28: the digits-only pairing code is protected by an attempt limit. It is
        // wired here, at the one place that already adds middleware after Build.
        app.UsePairingAttemptLimit();

        // Capture the ROOT provider now (after Build). Resolving from here instead of from
        // context.RequestServices keeps the write independent of any branch/scope quirks in
        // the re-executed error pipeline.
        var services = app.Services;
        app.UseWhen(
            context => context.Request.Path.Value?.Contains("/invoices", StringComparison.OrdinalIgnoreCase) == true,
            branch => branch.UseExceptionHandler(handler => handler.Run(async context =>
            {
                var exception = context.Features.Get<IExceptionHandlerFeature>()?.Error
                    ?? new InvalidOperationException("Unknown invoice endpoint failure.");
                try
                {
                    services.GetService<HubOperationalLog>()?.Write(BuildEventLine(exception));
                }
                catch (Exception)
                {
                    // A failing log write must never mask the client response.
                }

                context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                context.Response.ContentType = "application/json; charset=utf-8";
                await context.Response.WriteAsync(BuildClientBody());
            })));
        return app;
    }

    /// <summary>Single-line, redaction-ready log event. Public so the integration tests can pin it.</summary>
    public static string BuildEventLine(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        var stack = "none";
        if (!string.IsNullOrWhiteSpace(exception.StackTrace))
        {
            stack = string.Join(" | ", exception.StackTrace
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(line => line.Trim())
                .Where(line => line.Length > 0)
                .Take(MaxStackLines));
        }

        var line = $"{LogEvent} type={exception.GetType().FullName} message={OneLine(exception.Message)} stack={stack}";
        return line.Length <= MaxEventLength ? line : line[..MaxEventLength];
    }

    /// <summary>JSON error body with the stable code. NO stack, NO internals.</summary>
    public static string BuildClientBody() =>
        JsonSerializer.Serialize(
            new HubErrorBody(StableCode, "An unexpected error occurred. The operation was not applied.", "NONE"),
            HubJson.Options);

    private static string OneLine(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "(none)" : value.Replace('\r', ' ').Replace('\n', ' ').Trim();
}
