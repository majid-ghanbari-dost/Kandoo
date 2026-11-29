using System.Globalization;
using System.Text;

namespace Kandoo.Core;

/// <summary>
/// A bounded, local-only writer for the <c>&lt;dataRoot&gt;\logs</c> folder (C-PLAT item 5).
/// </summary>
/// <remarks>
/// The app side of the log folder is already served by <c>StorePageDiagnostics</c> (C-WIN-B,
/// Decision 76), which writes redacted page diagnostics there. The Hub was the part still missing:
/// it created the folder, printed it in FIRST-RUN.txt, and only ever logged when
/// <c>Hub:LogDirectory</c> was configured — which it never was. So a Hub process that misbehaved
/// left no file for the owner or a support agent to read, and the diagnostics the app collects
/// were the only half of the story.
///
/// This type is the Hub's writer. Rules it holds to, because it runs beside a shop that must
/// keep selling while it does so:
/// - <b>local only</b> — it writes files and never opens a socket. Nothing leaves the machine;
/// - <b>never throws</b> — a logging call that fails must not become a second failure on the
///   path that was already going wrong, so every I/O error is swallowed;
/// - <b>bounded</b> — one file per day, and old files are pruned, so a shop that runs for a year
///   does not fill a disk with logs;
/// - <b>no secrets</b> — 32-bit personal data such as a session token or a phone number must be
///   written through <see cref="Redact"/> by the caller; the writer itself never dumps request
///   bodies or tokens.
/// </remarks>
public sealed class OperationLogWriter
{
    /// <summary>Default number of daily files kept before the oldest are pruned.</summary>
    public const int DefaultRetainedDays = 14;

    private static readonly UTF8Encoding Utf8WithoutBom = new(false);
    private readonly object _gate = new();
    private readonly Func<DateTimeOffset> _utcNow;
    private readonly int _retainedDays;

    public OperationLogWriter(string directory, Func<DateTimeOffset>? utcNow = null, int retainedDays = DefaultRetainedDays)
    {
        if (string.IsNullOrWhiteSpace(directory))
        {
            throw new ArgumentException("Log directory is required.", nameof(directory));
        }

        if (retainedDays < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(retainedDays), retainedDays, "Keep at least one day of logs.");
        }

        Directory = directory;
        _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
        _retainedDays = retainedDays;
    }

    /// <summary>Absolute path of the folder that holds the daily log files.</summary>
    public string Directory { get; }

    /// <summary>Path of the log file for the current UTC day.</summary>
    public string CurrentFilePath => PathFor(_utcNow());

    /// <summary>The daily file naming rule: <c>kandoo-YYYY-MM-DD.log</c>, in UTC.</summary>
    public static string FileNameFor(DateTimeOffset timestamp) =>
        "kandoo-" + timestamp.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".log";

    private string PathFor(DateTimeOffset timestamp) => Path.Combine(Directory, FileNameFor(timestamp));

    /// <summary>Appends one line. Returns false when the write could not happen; never throws.</summary>
    public bool Write(string level, string component, string message, Exception? exception = null)
    {
        if (string.IsNullOrWhiteSpace(level) || string.IsNullOrWhiteSpace(component))
        {
            return false;
        }

        try
        {
            var now = _utcNow();
            var line = FormatLine(now, level, component, message, exception);

            lock (_gate)
            {
                System.IO.Directory.CreateDirectory(Directory);
                File.AppendAllText(PathFor(now), line, Utf8WithoutBom);
                PruneOldFiles(now);
            }

            return true;
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException or
            System.Security.SecurityException or NotSupportedException or ArgumentException)
        {
            // Logging must never be the reason an operation fails.
            return false;
        }
    }

    /// <summary>Convenience wrapper for a failed operation.</summary>
    public bool Error(string component, string message, Exception exception) =>
        Write("ERROR", component, message, exception);

    /// <summary>
    /// The exact line format, kept deterministic so the tests can pin it:
    /// <c>2026-11-29T08:02:11Z ERROR Component message :: ExceptionType: detail</c>
    /// </summary>
    public static string FormatLine(DateTimeOffset timestamp, string level, string component, string message, Exception? exception)
    {
        var builder = new StringBuilder()
            .Append(timestamp.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture))
            .Append(' ')
            .Append(level.Trim().ToUpperInvariant())
            .Append(' ')
            .Append(component.Trim())
            .Append(' ')
            .Append(OneLine(message));

        if (exception is not null)
        {
            builder.Append(" :: ")
                .Append(exception.GetType().Name)
                .Append(": ")
                .Append(OneLine(exception.Message));
        }

        return builder.AppendLine().ToString();
    }

    /// <summary>
    /// Collapses newlines so one event is always one line: a stack trace or an invoice body must
    /// not turn a log file into an unreadable blob, and a crafted message must not be able to
    /// forge a second log entry.
    /// </summary>
    private static string OneLine(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return "-";
        }

        // Collapse every whitespace run to a single space: replacing CR and LF one by one would
        // turn a Windows "\r\n" into two spaces and leave ragged gaps in the log.
        var collapsed = System.Text.RegularExpressions.Regex.Replace(text, @"\s+", " ").Trim();
        return collapsed.Length == 0 ? "-" : collapsed;
    }

    /// <summary>
    /// Replaces values that must never sit in a plain text file on a shop PC: phone numbers,
    /// session tokens, and anything a caller marks as secret. Returns the text unchanged when it
    /// has nothing to hide, so it is safe to run over everything.
    /// </summary>
    public static string Redact(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var result = text;
        // Bearer/device tokens: long opaque runs of base64url-ish characters.
        result = System.Text.RegularExpressions.Regex.Replace(
            result,
            @"[A-Za-z0-9_\-]{32,}",
            "<redacted>");
        // Iranian mobile numbers, with or without separators.
        result = System.Text.RegularExpressions.Regex.Replace(
            result,
            @"(?<!\d)(?:\+?98|0)?9\d{9}(?!\d)",
            "<phone>");
        return result;
    }

    private void PruneOldFiles(DateTimeOffset now)
    {
        var cutoff = now.UtcDateTime.Date.AddDays(-(_retainedDays - 1));
        foreach (var path in System.IO.Directory.EnumerateFiles(Directory, "kandoo-*.log"))
        {
            var name = Path.GetFileNameWithoutExtension(path);
            var stamp = name.Length >= "kandoo-YYYY-MM-DD".Length
                ? name["kandoo-".Length..]
                : null;

            if (stamp is null ||
                !DateTime.TryParseExact(stamp, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var fileDate))
            {
                continue;
            }

            if (fileDate.Date < cutoff)
            {
                try
                {
                    File.Delete(path);
                }
                catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
                {
                    // A locked old file is not worth failing today's write over.
                }
            }
        }
    }
}
