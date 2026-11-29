using System.Globalization;
using System.Text.RegularExpressions;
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
            // Defense in depth (Q-REVIEW-PR60-2 note 3): redaction happens here, not only by
            // caller convention, so one forgetful caller -- especially one logging
            // exception.Message, which can embed a request body -- cannot write a token to disk.
            // Redact is idempotent, so a caller that already redacted loses nothing.
            .Append(OneLine(Redact(message)));

        if (exception is not null)
        {
            builder.Append(" :: ")
                .Append(exception.GetType().Name)
                .Append(": ")
                .Append(OneLine(Redact(exception.Message)));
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
    /// An identifier a support agent needs in order to correlate a failure: a GUID in any of its
    /// usual spellings, or a hex digest (SHA-256, SHA-1, MD5) of 32 or more characters.
    /// </summary>
    /// <remarks>
    /// These are <b>not</b> secrets — <c>StoreId</c>, <c>DeviceId</c>, <c>OperationId</c> and
    /// <c>EntryHash</c> are exactly what a support call needs. They are defined or generated by
    /// the product (GUID <c>N</c> is <c>Guid.NewGuid().ToString("N")</c> in this codebase), never
    /// random secrets, so protecting their shape cannot hide a token.
    /// </remarks>
    public static readonly Regex IdentifierPattern = new(
        @"\b[0-9a-fA-F]{8}(?:-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}\b"
        + @"|\b[0-9a-fA-F]{32,}\b",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    /// <summary>
    /// A bearer/device token: a long opaque run of base64url characters that is <b>not</b> an
    /// identifier and would not look like ordinary prose.
    /// </summary>
    /// <remarks>
    /// Q-REVIEW-PR60-2 finding 1: the old pattern was <c>[A-Za-z0-9_-]{32,}</c>, which matched every
    /// GUID and every SHA-256 hash and replaced the identifiers a support agent needs with
    /// <c>&lt;redacted&gt;</c>. The pattern now requires either a character outside base64url
    /// (the base64 <c>+</c>/<c>/</c>/<c>=</c> alphabet) plus length, or at least one character from
    /// <c>g-z</c>/<c>G-Z</c> in a 40+ run. A hex digest cannot satisfy either; a 40-char random
    /// token contains a non-hex letter with probability 1 - 16/64 = 75% per character, so all-hex
    /// is a 4^-40 event.
    /// </remarks>
    public static readonly Regex TokenPattern = new(
        // A real token carries case and digits together. A long ordinary word or an underscore
        // identifier is all one case, so these three branches do not swallow prose.
        @"(?=[A-Za-z0-9_+/=]*[0-9])(?=[A-Za-z0-9_+/=]*[a-z])(?=[A-Za-z0-9_+/=]*[A-Z])[A-Za-z0-9_+/=]{20,}={0,2}"
        + @"|\b(?=[A-Za-z0-9_-]{40,}\b)(?=[_-]*[g-zG-Z])"
        + @"(?=[A-Za-z0-9_-]*[0-9])(?=[A-Za-z0-9_-]*[A-Z])[A-Za-z0-9_-]{40,}\b",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    /// <summary>
    /// An Iranian mobile number, tolerant of the separators people and UIs actually use
    /// (<c>0912-345-6789</c>, <c>0912 345 6789</c>, <c>+98 912 345 6789</c>) and of the Persian and
    /// Arabic-Indic digits a shop's keyboard produces.
    /// </summary>
    /// <remarks>
    /// Q-REVIEW-PR60-2 note 2: the previous pattern and its comment disagreed — the comment said
    /// "with or without separators", the regex only matched contiguous digits, so
    /// <c>0912-345-6789</c> went to disk unredacted. The separator alternatives are bounded
    /// (<c>{0,2}</c> of up to three separator characters) so the pattern stays linear.
    /// </remarks>
    public static readonly Regex PhonePattern = new(
        // Guards first: not inside a hex run (a GUID segment), not inside a GUID's hyphenated shape.
        @"(?<![0-9A-Fa-f۰-۹٠-٩])(?<![0-9A-Fa-f]{4}-)"
        // Two shapes, because the parentheses move between them:
        //   (0912) 345 6789  -- 0 + 912 sit inside the parens, the remaining seven follow
        //   (+98) 912 345 6789 / 0098 912... / 0912 345 6789 / 9123456789 -- nine follow the 9
        + @"(?:\((?:0|۰|٠)?[9۹٩](?:[ \-\u00A0\u200C]?[0-9۰-۹٠-٩]){2}\)[ \-\u00A0\u200C]{0,2}"
        + @"(?:[ \-\u00A0\u200C]?[0-9۰-۹٠-٩]){7}"
        + @"|(?:(?:\(\+?|00|\+)?(?:98|۹۸|٩٨)\)?[ \-\u00A0\u200C]{0,2})?"
        + @"(?:\(0\)|0|۰|٠)?[ \-\u00A0\u200C]{0,2}"
        + @"[9۹٩](?:[ \-\u00A0\u200C]{0,2}[0-9۰-۹٠-٩]){9})"
        + @"(?![0-9A-Za-z۰-۹٠-٩])(?!-[0-9A-Fa-f]{4})"
        // A run of digits followed by a currency word is an AMOUNT, not a phone number. Redacting
        // a price makes the diagnostics useless and hides nothing about a person.
        + @"(?!\s*(?:ریال|تومان|Rials?|Tomans?))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    /// <summary>
    /// Replaces values that must never sit in a plain text file on a shop PC — session/device
    /// tokens and phone numbers — while leaving the identifiers a support agent needs intact.
    /// Safe to run over anything, including text that has already been redacted.
    /// </summary>
    public static string Redact(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        // Order matters. Identifiers are lifted out first so the token rule cannot see them, then
        // restored at the end. The placeholder is made of characters the token rule cannot match,
        // and it carries an ordinal so two GUIDs in one message do not collapse into one value.
        var protectedIdentifiers = new List<string>();
        var guarded = IdentifierPattern.Replace(text, match =>
        {
            protectedIdentifiers.Add(match.Value);
            return "\u0001ID" + (protectedIdentifiers.Count - 1).ToString(CultureInfo.InvariantCulture) + "\u0001";
        });

        var redacted = PhonePattern.Replace(guarded, "<phone>");
        redacted = TokenPattern.Replace(redacted, "<redacted>");

        for (var i = 0; i < protectedIdentifiers.Count; i++)
        {
            redacted = redacted.Replace(
                "\u0001ID" + i.ToString(CultureInfo.InvariantCulture) + "\u0001",
                protectedIdentifiers[i],
                StringComparison.Ordinal);
        }

        return redacted;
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
