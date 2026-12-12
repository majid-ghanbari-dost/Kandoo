using System.Globalization;
using System.Text;

namespace Kandoo.Core;

/// <summary>Normalization used only for same-level product-group duplicate checks.</summary>
public static class ProductGroupNameNormalizer
{
    public static string NormalizeForDuplicateCheck(string? value)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        var result = new StringBuilder(trimmed.Length);
        foreach (var character in trimmed)
        {
            var mapped = character switch
            {
                '\u064A' => '\u06CC', // Arabic yeh → Persian yeh.
                '\u0643' => '\u06A9', // Arabic kaf → Persian kaf.
                _ => character
            };

            if (char.GetUnicodeCategory(mapped) == UnicodeCategory.DecimalDigitNumber)
            {
                var digit = (int)char.GetNumericValue(mapped);
                if (digit is >= 0 and <= 9)
                {
                    result.Append((char)('0' + digit));
                    continue;
                }
            }

            result.Append(mapped);
        }

        return result.ToString();
    }

    public static bool AreDuplicates(string? first, string? second)
    {
        var normalizedFirst = NormalizeForDuplicateCheck(first);
        var normalizedSecond = NormalizeForDuplicateCheck(second);
        return normalizedFirst.Length > 0 &&
               string.Equals(normalizedFirst, normalizedSecond, StringComparison.Ordinal);
    }
}
