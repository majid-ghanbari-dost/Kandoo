using System.Globalization;

namespace Kandoo.HolooConnector;

/// <summary>
/// Chronological parsing and ordering helpers for mixed Holoo timestamps:
/// ISO-8601 UTC/offset, Gregorian slash/dash dates (M/d/yyyy or yyyy-MM-dd),
/// and Jalali (Solar Hijri) 13xx/14xx dates converted via <see cref="PersianCalendar"/>.
/// Avoids ordinal string misordering across mixed date formats.
/// </summary>
internal static class HolooDateUtil
{
    private static readonly PersianCalendar Jalali = new();

    public static string NormalizeDigits(string raw)
    {
        if (string.IsNullOrEmpty(raw))
            return raw;

        Span<char> buffer = raw.Length <= 256 ? stackalloc char[raw.Length] : new char[raw.Length];
        for (var i = 0; i < raw.Length; i++)
        {
            var ch = raw[i];
            buffer[i] = ch switch
            {
                >= '\u06F0' and <= '\u06F9' => (char)('0' + ch - '\u06F0'),
                >= '\u0660' and <= '\u0669' => (char)('0' + ch - '\u0660'),
                _ => ch,
            };
        }

        return new string(buffer);
    }

    public static bool TryParseTimestamp(string? raw, out DateTimeOffset timestamp)
    {
        timestamp = default;
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        var trimmed = NormalizeDigits(raw.Trim());

        // Detect Jalali YYYY/MM/DD or YYYY-MM-DD (12xx..15xx) before Gregorian DateTimeOffset.TryParse
        // so Jalali strings are converted accurately via PersianCalendar instead of rejected or misparsed.
        if (TryParseJalali(trimmed, out timestamp))
            return true;

        if (DateTimeOffset.TryParse(
                trimmed,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var parsed) &&
            parsed.Year >= 1900)
        {
            timestamp = parsed;
            return true;
        }

        return false;
    }

    public static int CompareTimestamps(string? left, string? right)
    {
        var hasLeft = TryParseTimestamp(left, out var leftDto);
        var hasRight = TryParseTimestamp(right, out var rightDto);

        if (hasLeft && hasRight)
            return leftDto.CompareTo(rightDto);
        if (hasLeft != hasRight)
            return hasLeft ? 1 : -1;

        return StringComparer.Ordinal.Compare(left ?? string.Empty, right ?? string.Empty);
    }

    public static string? MaxTimestamp(IEnumerable<string?> rawTimestamps)
    {
        string? bestRaw = null;
        DateTimeOffset? bestParsed = null;

        foreach (var raw in rawTimestamps)
        {
            if (string.IsNullOrWhiteSpace(raw))
                continue;

            var trimmed = raw.Trim();
            if (TryParseTimestamp(trimmed, out var parsed))
            {
                if (!bestParsed.HasValue || parsed > bestParsed.Value)
                {
                    bestParsed = parsed;
                    bestRaw = trimmed;
                }
            }
            else if (!bestParsed.HasValue &&
                     (bestRaw is null || StringComparer.Ordinal.Compare(trimmed, bestRaw) > 0))
            {
                bestRaw = trimmed;
            }
        }

        return bestRaw;
    }

    private static bool TryParseJalali(string trimmed, out DateTimeOffset timestamp)
    {
        timestamp = default;

        var timePart = string.Empty;
        var datePart = trimmed;
        var sepIdx = trimmed.IndexOfAny([' ', 'T']);
        if (sepIdx > 0)
        {
            datePart = trimmed[..sepIdx];
            timePart = trimmed[(sepIdx + 1)..].TrimEnd('Z');
        }

        var parts = datePart.Split(['/', '-']);
        if (parts.Length != 3 ||
            !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var year) ||
            !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var month) ||
            !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var day))
        {
            return false;
        }

        if (year is < 1200 or > 1599 || month is < 1 or > 12 || day is < 1 or > 31)
            return false;

        int hour = 0, minute = 0, second = 0;
        if (!string.IsNullOrEmpty(timePart))
        {
            if (TimeSpan.TryParse(timePart, CultureInfo.InvariantCulture, out var ts))
            {
                hour = ts.Hours;
                minute = ts.Minutes;
                second = ts.Seconds;
            }
        }

        try
        {
            var dt = Jalali.ToDateTime(year, month, day, hour, minute, second, 0);
            timestamp = new DateTimeOffset(DateTime.SpecifyKind(dt, DateTimeKind.Utc));
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            return false;
        }
    }
}
