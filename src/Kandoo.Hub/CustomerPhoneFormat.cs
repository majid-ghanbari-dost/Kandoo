using System.Text;

namespace Kandoo.Hub;

/// <summary>
/// PM 2026-12-19, #129 diagnostics: the Windows app sends the customer mobile the way a person types
/// it (09123456789), but the Hub's <c>PhoneNormalizer</c> only accepts the international form and
/// threw <c>ArgumentException</c> ("The synthetic phone must use international '+' syntax") from
/// <c>DraftLockManager.Get</c>. Nothing caught it, so every draft with a typed Iranian number ended
/// in HTTP 500 with an empty body. The draft endpoint now turns the usual Iranian spellings into
/// the international form and answers a wrong number with HTTP 400, never 500.
/// </summary>
internal static class CustomerPhoneFormat
{
    /// <summary>Returns the international form (+98...) or null when the text is not a usable mobile number.</summary>
    public static string? Normalize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var digits = new StringBuilder();
        foreach (var ch in raw)
        {
            if (char.IsDigit(ch))
            {
                // Persian and Arabic-Indic digits are digits too: fold them to 0-9.
                digits.Append((char)('0' + (int)char.GetNumericValue(ch)));
            }
        }

        var value = digits.ToString();
        if (raw.TrimStart().StartsWith('+'))
        {
            return value.Length >= 8 ? "+" + value : null;
        }

        if (value.StartsWith("0098", StringComparison.Ordinal) && value.Length == 14)
        {
            return "+98" + value[4..];
        }

        if (value.StartsWith("98", StringComparison.Ordinal) && value.Length == 12)
        {
            return "+" + value;
        }

        if (value.StartsWith("09", StringComparison.Ordinal) && value.Length == 11)
        {
            return "+98" + value[1..];
        }

        if (value.StartsWith('9') && value.Length == 10)
        {
            return "+98" + value;
        }

        return null;
    }
}
