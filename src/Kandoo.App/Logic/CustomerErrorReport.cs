using System;

namespace Kandoo.App.Logic;

/// <summary>
/// M-025 §4 parity (dispatch round 4, R-028 row 8): the screen shows only the ruled friendly
/// sentence plus retry; the technical text (exception, endpoint, timing) exists ONLY in the
/// support report behind the «کپی گزارش خطا» action. This builder is plain logic (net8.0,
/// MAUI-free) so the contract is enforced failing-build: the report carries the technical
/// detail, the customer-facing sentences never do.
/// </summary>
public static class CustomerErrorReport
{
    public static string Build(string context, string? endpoint, Exception? error) =>
        string.Join(
            "\n",
            HubServiceMessages.ReportHeader,
            "context: " + context,
            "endpoint: " + (string.IsNullOrWhiteSpace(endpoint) ? "(none)" : endpoint),
            "error: " + (error is null ? "(none)" : error.GetType().FullName + ": " + error.Message),
            "at (utc): " + DateTime.UtcNow.ToString("o"));
}
