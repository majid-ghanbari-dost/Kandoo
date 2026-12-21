using System.Text;

namespace Kandoo.Hub;

/// <summary>
/// Normalizes Iranian mobile numbers supplied by a store operator to the international +98 form.
/// Only Iranian mobile numbers are accepted; fixed-line and malformed values are rejected.
/// </summary>
public static class CustomerPhoneFormat
{
    /// <summary>Returns +98 followed by the ten-digit mobile number, or null for invalid input.</summary>
    public static string? Normalize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var trimmed = raw.Trim();
        var hasLeadingPlus = trimmed.StartsWith('+');
        var digits = new StringBuilder(trimmed.Length);

        for (var index = 0; index < trimmed.Length; index++)
        {
            var ch = trimmed[index];
            // Normalize ASCII, Arabic-Indic, and Persian decimal digits explicitly.
            // Char.GetNumericValue is not a reliable decimal-digit decoder for every Unicode digit.
            if (ch is >= '0' and <= '9')
            {
                digits.Append(ch);
                continue;
            }

            if (ch is >= '\u0660' and <= '\u0669')
            {
                digits.Append((char)('0' + (ch - '\u0660')));
                continue;
            }

            if (ch is >= '\u06F0' and <= '\u06F9')
            {
                digits.Append((char)('0' + (ch - '\u06F0')));
                continue;
            }

            if (char.IsDigit(ch))
            {
                return null;
            }

            // Permit common visual separators, but reject letters, extensions, and misplaced '+'
            // rather than silently stripping arbitrary input into a different phone number.
            if (ch is ' ' or '-' or '(' or ')' or '\t')
            {
                continue;
            }

            if (ch == '+' && index == 0 && hasLeadingPlus)
            {
                continue;
            }

            return null;
        }

        var value = digits.ToString();

        if (hasLeadingPlus)
        {
            return value.Length == 12 && value.StartsWith("989", StringComparison.Ordinal)
                ? "+" + value
                : null;
        }

        if (value.StartsWith("0098", StringComparison.Ordinal) && value.Length == 14)
        {
            return value.StartsWith("00989", StringComparison.Ordinal) ? "+98" + value[4..] : null;
        }

        if (value.StartsWith("98", StringComparison.Ordinal) && value.Length == 12)
        {
            return value.StartsWith("989", StringComparison.Ordinal) ? "+" + value : null;
        }

        if (value.Length == 11 && value.StartsWith("09", StringComparison.Ordinal))
        {
            return "+98" + value[1..];
        }

        if (value.Length == 10 && value.StartsWith('9'))
        {
            return "+98" + value;
        }

        return null;
    }
}
