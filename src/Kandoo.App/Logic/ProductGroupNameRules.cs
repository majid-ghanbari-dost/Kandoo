using System.Globalization;
using System.Text;

namespace Kandoo.App;

/// <summary>
/// M-026 §1 (PM ruling 2026-12-06): name checks for the inline «+ گروه» / «+ زیرگروه» popover.
/// A name must not be empty, and must not repeat a sibling at the same level. Comparison happens
/// after trimming, after mapping the Arabic yeh/kaf to the Persian letters and after mapping
/// Arabic-Indic and Persian digits to ASCII digits, so «بادكنك» and «بادکنک» are the same name.
/// Two levels only: a group has no parent, a subgroup has exactly one.
/// </summary>
public static class ProductGroupNameRules
{
    public const string EmptyMessage = "نام گروه نمی‌تواند خالی باشد.";
    public const string DuplicateMessage = "گروهی با همین نام در این سطح وجود دارد.";

    /// <summary>Canonical form used for duplicate comparison only; never stored or displayed.</summary>
    public static string NormalizeForComparison(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(value.Length);
        foreach (var character in value.Trim())
        {
            builder.Append(character switch
            {
                '\u064A' => '\u06CC', // Arabic yeh  ي -> Persian yeh  ی
                '\u0649' => '\u06CC', // Arabic alef maksura ى -> Persian yeh
                '\u0643' => '\u06A9', // Arabic kaf  ك -> Persian kaf  ک
                >= '\u0660' and <= '\u0669' => (char)('0' + (character - '\u0660')), // Arabic-Indic digits
                >= '\u06F0' and <= '\u06F9' => (char)('0' + (character - '\u06F0')), // Persian digits
                _ => character
            });
        }

        // Collapse runs of whitespace so «بادکنک  کرومی» equals «بادکنک کرومی».
        var collapsed = new StringBuilder(builder.Length);
        var lastWasSpace = false;
        foreach (var character in builder.ToString())
        {
            var isSpace = char.IsWhiteSpace(character);
            if (isSpace)
            {
                if (!lastWasSpace)
                {
                    collapsed.Append(' ');
                }
            }
            else
            {
                collapsed.Append(character);
            }

            lastWasSpace = isSpace;
        }

        return collapsed.ToString().Trim().ToLower(CultureInfo.InvariantCulture);
    }

    public static bool IsDuplicate(string? candidate, IEnumerable<string?> existingSiblingNames)
    {
        var normalized = NormalizeForComparison(candidate);
        if (normalized.Length == 0)
        {
            return false;
        }

        foreach (var existing in existingSiblingNames)
        {
            if (string.Equals(NormalizeForComparison(existing), normalized, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the error message to show, or <c>null</c> when the name may be saved.</summary>
    public static string? Validate(string? candidate, IEnumerable<string?> existingSiblingNames)
    {
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return EmptyMessage;
        }

        return IsDuplicate(candidate, existingSiblingNames) ? DuplicateMessage : null;
    }
}
