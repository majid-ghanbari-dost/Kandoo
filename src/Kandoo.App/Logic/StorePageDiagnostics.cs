using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Kandoo.App.Logic;

namespace Kandoo.App;

/// <summary>
/// Builds token-redacted diagnostic reports for C-WIN-B store screens (<c>States.dc.html</c>)
/// and appends bounded daily UI diagnostic entries under <c>&lt;KandooDataRoot&gt;\logs</c>.
/// Never transmits data over the network.
/// </summary>
public sealed class StorePageDiagnostics
{
    public const int MaxRetainedLogFiles = 14;
    private static readonly UTF8Encoding Utf8WithoutBom = new(false);

    private static readonly Regex BearerRegex = new(
        @"Bearer\s+[A-Za-z0-9\-._~+/]+=*",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex JsonSecretRegex = new(
        "(\"(?:session_token|device_token|api_key|token|authorization|password)\"\\s*:\\s*\")([^\"]*)(\")",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex QuerySecretRegex = new(
        @"([?&](?:token|session_token|device_token|api_key|key|sig)=)[^&\s""']+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex UrlUserInfoRegex = new(
        @"(https?://)[^/\s:@]+:[^/\s@]+@",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex PrefixedIranianPhoneRegex = new(
        @"(?<![0-9A-Fa-f۰-۹٠-٩])(?<![0-9A-Fa-f]{4}-)(?:(?:\(\+?(?:98|۹۸|٩٨)\)|\+?(?:98|۹۸|٩٨))[ \t\u00A0\u2009\-–]?(?:\([9۹٩][0-9۰-۹٠-٩]{2}\)|[9۹٩](?:[ \t\u00A0\u2009\-–]?[0-9۰-۹٠-٩]){2})|\([0۰٠][9۹٩][0-9۰-۹٠-٩]{2}\)|[0۰٠][ \t\u00A0\u2009\-–]?[9۹٩](?:[ \t\u00A0\u2009\-–]?[0-9۰-۹٠-٩]){2})(?:[ \t\u00A0\u2009\-–]?[0-9۰-۹٠-٩]){7}(?![0-9A-Fa-f۰-۹٠-٩])(?!-[0-9A-Fa-f]{4})",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex BareNationalIranianPhoneRegex = new(
        @"(?<![0-9A-Fa-f۰-۹٠-٩+])(?<![0-9A-Fa-f]{4}-)[9۹٩][0-9۰-۹٠-٩]{2}[ \t\u00A0\u2009\-–]?[0-9۰-۹٠-٩]{3}[ \t\u00A0\u2009\-–]?[0-9۰-۹٠-٩]{4}(?![0-9A-Fa-f۰-۹٠-٩])(?!-[0-9A-Fa-f]{4})(?!\s*(?:ریال|تومان|Rials?|Tomans?))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Lazy<StorePageDiagnostics> LazyDefault =
        new(() => new StorePageDiagnostics(ResolveDefaultLogsDirectory()));

    private readonly object _gate = new();
    private readonly Func<DateTimeOffset> _utcNow;

    public StorePageDiagnostics(string logsDirectory, Func<DateTimeOffset>? utcNow = null)
    {
        if (string.IsNullOrWhiteSpace(logsDirectory))
        {
            throw new ArgumentException("Logs directory is required.", nameof(logsDirectory));
        }

        LogsDirectory = logsDirectory.Trim();
        _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
    }

    public static StorePageDiagnostics Default => LazyDefault.Value;

    public string LogsDirectory { get; }

    public string GetDailyLogPath(DateTimeOffset utc) =>
        Path.Combine(
            LogsDirectory,
            string.Create(CultureInfo.InvariantCulture, $"kandoo-ui-diagnostics-{utc:yyyy-MM-dd}.log"));

    public static string ResolveDefaultLogsDirectory(string? configuredDataDirectory = null) =>
        Path.Combine(StoreLocalSettingsStore.ResolveInstalledDataRoot(configuredDataDirectory), "logs");

    public static string RecordPageError(
        string source,
        Exception exception,
        HubConnectionSettings? settings = null,
        string? appVersion = null)
    {
        try
        {
            return Default.RecordDiagnostic(
                source,
                exception,
                hubBaseUrl: settings?.BaseUrl,
                storeId: settings?.StoreId,
                appVersion: appVersion ?? typeof(StorePageDiagnostics).Assembly.GetName().Version?.ToString());
        }
        catch
        {
            return FormatDiagnostic(
                source,
                exception,
                DateTimeOffset.UtcNow,
                logsDirectory: string.Empty,
                hubBaseUrl: settings?.BaseUrl,
                storeId: settings?.StoreId,
                appVersion: appVersion);
        }
    }

    public string RecordDiagnostic(
        string source,
        Exception exception,
        string? hubBaseUrl = null,
        Guid? storeId = null,
        string? appVersion = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        ArgumentNullException.ThrowIfNull(exception);

        var now = _utcNow();
        var report = FormatDiagnostic(
            source,
            exception,
            now,
            LogsDirectory,
            hubBaseUrl,
            storeId,
            appVersion);

        lock (_gate)
        {
            TryAppendLogEntryUnderGate(now, source, report);
        }

        return report;
    }

    public string BuildSummaryBundle(
        string? lastUnhandledCrash,
        string? hubBaseUrl = null,
        Guid? storeId = null,
        string? appVersion = null,
        int maxTailLines = 40)
    {
        var now = _utcNow();
        lock (_gate)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Kandoo diagnostic bundle");
            sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"UTC: {now:O}"));
            sb.AppendLine($"Jalali: {HubStatusRow.FormatPersianTimestamp(now)}");
            if (!string.IsNullOrWhiteSpace(appVersion))
            {
                sb.AppendLine($"AppVersion: {RedactSecrets(appVersion.Trim())}");
            }

            sb.AppendLine($"OS: {RuntimeInformation.OSDescription.Trim()}");
            sb.AppendLine($"LogsDirectory: {LogsDirectory}");
            if (!string.IsNullOrWhiteSpace(hubBaseUrl))
            {
                sb.AppendLine($"HubUrl: {RedactSecrets(hubBaseUrl.Trim())}");
            }

            if (storeId is Guid sid && sid != Guid.Empty)
            {
                sb.AppendLine($"StoreId: {sid:D}");
            }

            sb.AppendLine();
            if (!string.IsNullOrWhiteSpace(lastUnhandledCrash))
            {
                sb.AppendLine("--- Last Unhandled Crash ---");
                sb.AppendLine(RedactSecrets(lastUnhandledCrash.TrimEnd()));
            }
            else
            {
                sb.AppendLine("LastUnhandledCrash: none");
            }

            var tail = TryReadLatestLogTailUnderGate(Math.Max(1, maxTailLines));
            if (!string.IsNullOrWhiteSpace(tail))
            {
                sb.AppendLine();
                sb.AppendLine("--- Recent UI Diagnostic Log Tail ---");
                sb.AppendLine(tail.TrimEnd());
            }

            return sb.ToString();
        }
    }

    public static string FormatDiagnostic(
        string source,
        Exception exception,
        DateTimeOffset utc,
        string logsDirectory,
        string? hubBaseUrl = null,
        Guid? storeId = null,
        string? appVersion = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        ArgumentNullException.ThrowIfNull(exception);

        var sb = new StringBuilder();
        sb.AppendLine("Kandoo diagnostic report");
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"UTC: {utc:O}"));
        sb.AppendLine($"Jalali: {HubStatusRow.FormatPersianTimestamp(utc)}");
        sb.AppendLine($"Source: {RedactSecrets(source.Trim())}");
        if (!string.IsNullOrWhiteSpace(appVersion))
        {
            sb.AppendLine($"AppVersion: {RedactSecrets(appVersion.Trim())}");
        }

        sb.AppendLine($"OS: {RuntimeInformation.OSDescription.Trim()}");
        if (!string.IsNullOrWhiteSpace(hubBaseUrl))
        {
            sb.AppendLine($"HubUrl: {RedactSecrets(hubBaseUrl.Trim())}");
        }

        if (storeId is Guid sid && sid != Guid.Empty)
        {
            sb.AppendLine($"StoreId: {sid:D}");
        }

        // M-025 item 5: the copied report must always name the log path, even when the diagnostic
        // file itself could not be written. The Hub writes kandoo-YYYY-MM-DD.log into this folder;
        // a report that says only "see the logs" sends support hunting.
        var effectiveLogs = string.IsNullOrWhiteSpace(logsDirectory)
            ? ResolveDefaultLogsDirectory()
            : logsDirectory.Trim();
        sb.AppendLine($"{HubServiceMessages.LogsPathLabel}: {effectiveLogs}");
        // Two writers, two names, both in that folder (M-025 item 5):
        //   hub-YYYYMMDD.log            the Hub host events (HubOperationalLog.Write)
        //   kandoo-ui-diagnostics-*.log the app's own page errors and the crash tail
        sb.AppendLine($"HubLogFilePattern: {Path.Combine(effectiveLogs, "hub-*.log")}");
        sb.AppendLine($"AppLogFilePattern: {Path.Combine(effectiveLogs, "kandoo-ui-diagnostics-*.log")}");

        sb.AppendLine($"ExceptionType: {exception.GetType().FullName}");
        sb.AppendLine($"Message: {RedactSecrets(exception.Message)}");
        return sb.ToString();
    }

    public static string RedactSecrets(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var redacted = BearerRegex.Replace(text, "Bearer [REDACTED]");
        redacted = JsonSecretRegex.Replace(redacted, "$1[REDACTED]$3");
        redacted = QuerySecretRegex.Replace(redacted, "$1[REDACTED]");
        redacted = UrlUserInfoRegex.Replace(redacted, "$1[REDACTED]@");
        redacted = PrefixedIranianPhoneRegex.Replace(redacted, "[REDACTED_PHONE]");
        redacted = BareNationalIranianPhoneRegex.Replace(redacted, "[REDACTED_PHONE]");
        return redacted;
    }

    private void TryAppendLogEntryUnderGate(DateTimeOffset utc, string source, string body)
    {
        try
        {
            Directory.CreateDirectory(LogsDirectory);
            var logPath = GetDailyLogPath(utc);
            var header = string.Create(
                CultureInfo.InvariantCulture,
                $"=== [DIAGNOSTIC] {utc:O} source={RedactSecrets(source.Trim())} ==={Environment.NewLine}");
            File.AppendAllText(logPath, header + body.TrimEnd() + Environment.NewLine + Environment.NewLine, Utf8WithoutBom);
            PruneOldLogFilesUnderGate();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            // Never fail UI recovery if the local log folder is read-only or unavailable.
        }
    }

    private void PruneOldLogFilesUnderGate()
    {
        try
        {
            if (!Directory.Exists(LogsDirectory))
            {
                return;
            }

            var files = Directory.GetFiles(LogsDirectory, "kandoo-ui-diagnostics-*.log")
                .OrderByDescending(Path.GetFileName, StringComparer.Ordinal)
                .ToArray();
            for (var i = MaxRetainedLogFiles; i < files.Length; i++)
            {
                try
                {
                    File.Delete(files[i]);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // Best-effort retention cleanup.
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Ignore directory enumeration failures.
        }
    }

    private string TryReadLatestLogTailUnderGate(int maxLines)
    {
        try
        {
            if (!Directory.Exists(LogsDirectory))
            {
                return string.Empty;
            }

            var newest = Directory.GetFiles(LogsDirectory, "kandoo-ui-diagnostics-*.log")
                .OrderByDescending(Path.GetFileName, StringComparer.Ordinal)
                .FirstOrDefault();
            if (newest is null || !File.Exists(newest))
            {
                return string.Empty;
            }

            var allLines = File.ReadAllLines(newest, Encoding.UTF8);
            var tail = allLines.Length <= maxLines
                ? allLines
                : allLines[^maxLines..];
            return string.Join(Environment.NewLine, tail);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return string.Empty;
        }
    }
}
