using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace Kandoo.App;

/// <summary>
/// Persists the most recent crash report atomically (<c>last-crash.txt</c>) and appends
/// token-redacted diagnostic/crash entries to a bounded daily log folder (<c>logs/kandoo-app-YYYY-MM-DD.log</c>).
/// Never transmits any data over the network.
/// </summary>
public sealed class CrashReportStore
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

    private readonly object _gate = new();
    private readonly Func<DateTimeOffset> _utcNow;

    public CrashReportStore(
        string directory,
        Func<DateTimeOffset>? utcNow = null,
        string? logsDirectory = null)
    {
        if (string.IsNullOrWhiteSpace(directory))
        {
            throw new ArgumentException("Crash report directory is required.", nameof(directory));
        }

        Directory = directory;
        LogsDirectory = string.IsNullOrWhiteSpace(logsDirectory)
            ? Path.Combine(directory, "logs")
            : logsDirectory.Trim();
        _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
    }

    public string Directory { get; }

    public string LogsDirectory { get; }

    public string ReportPath => Path.Combine(Directory, "last-crash.txt");

    public string GetDailyLogPath(DateTimeOffset utc) =>
        Path.Combine(
            LogsDirectory,
            string.Create(CultureInfo.InvariantCulture, $"kandoo-app-{utc:yyyy-MM-dd}.log"));

    public void Record(string source, Exception exception)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        ArgumentNullException.ThrowIfNull(exception);
        var now = _utcNow();
        var report = Format(source, exception, now);
        lock (_gate)
        {
            System.IO.Directory.CreateDirectory(Directory);
            var temporary = ReportPath + ".tmp";
            File.WriteAllText(temporary, report, Utf8WithoutBom);
            File.Move(temporary, ReportPath, true);

            TryAppendLogEntryUnderGate(now, "CRASH", source, report);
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
            TryAppendLogEntryUnderGate(now, "DIAGNOSTIC", source, report);
        }

        return report;
    }

    public string LoadLastReport()
    {
        lock (_gate)
        {
            return File.Exists(ReportPath) ? File.ReadAllText(ReportPath, Encoding.UTF8) : string.Empty;
        }
    }

    public string LoadDiagnosticBundle(
        string? appVersion = null,
        string? hubBaseUrl = null,
        Guid? storeId = null,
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

            var lastCrash = File.Exists(ReportPath) ? File.ReadAllText(ReportPath, Encoding.UTF8) : string.Empty;
            sb.AppendLine();
            if (!string.IsNullOrWhiteSpace(lastCrash))
            {
                sb.AppendLine("--- Last Unhandled Crash ---");
                sb.AppendLine(lastCrash.TrimEnd());
            }
            else
            {
                sb.AppendLine("LastUnhandledCrash: none");
            }

            var tail = TryReadLatestLogTailUnderGate(Math.Max(1, maxTailLines));
            if (!string.IsNullOrWhiteSpace(tail))
            {
                sb.AppendLine();
                sb.AppendLine("--- Recent Diagnostic Log Tail ---");
                sb.AppendLine(tail.TrimEnd());
            }

            return sb.ToString();
        }
    }

    public static string Format(string source, Exception exception, DateTimeOffset utc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        ArgumentNullException.ThrowIfNull(exception);
        var sanitizedException = RedactSecrets(exception.ToString());
        return string.Create(
            CultureInfo.InvariantCulture,
            $"Kandoo crash report\nUTC: {utc:O}\nSource: {RedactSecrets(source)}\n\n{sanitizedException}\n");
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

        if (!string.IsNullOrWhiteSpace(logsDirectory))
        {
            sb.AppendLine($"LogsDirectory: {logsDirectory.Trim()}");
        }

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
        return redacted;
    }

    private void TryAppendLogEntryUnderGate(DateTimeOffset utc, string kind, string source, string body)
    {
        try
        {
            System.IO.Directory.CreateDirectory(LogsDirectory);
            var logPath = GetDailyLogPath(utc);
            var header = string.Create(
                CultureInfo.InvariantCulture,
                $"=== [{kind}] {utc:O} source={RedactSecrets(source.Trim())} ==={Environment.NewLine}");
            File.AppendAllText(logPath, header + body.TrimEnd() + Environment.NewLine + Environment.NewLine, Utf8WithoutBom);
            PruneOldLogFilesUnderGate();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            // Never fail the caller if the local log folder is read-only or unavailable.
        }
    }

    private void PruneOldLogFilesUnderGate()
    {
        try
        {
            if (!System.IO.Directory.Exists(LogsDirectory))
            {
                return;
            }

            var files = System.IO.Directory.GetFiles(LogsDirectory, "kandoo-app-*.log")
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
            if (!System.IO.Directory.Exists(LogsDirectory))
            {
                return string.Empty;
            }

            var newest = System.IO.Directory.GetFiles(LogsDirectory, "kandoo-app-*.log")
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
