namespace Kandoo.App.Logic;

/// <summary>One choice of a <c>SearchableDropdown</c>: a stable id and the text the operator sees.</summary>
public sealed record DropdownItem(string Id, string Text);

/// <summary>
/// PO-10: the type-ahead rule of the group and subgroup dropdowns. Pure logic (no UI) so it is tested
/// directly. The operator types a few letters (for example «تش») and the list narrows to the
/// choices that start with, then contain, what was typed; Arabic and Persian letter variants, digits,
/// half-spaces and case do not get in the way.
/// </summary>
public static class DropdownFilter
{
    /// <summary>Normalises text for comparison only; the displayed text is never changed.</summary>
    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var builder = new System.Text.StringBuilder(value.Length);
        var lastWasSpace = false;
        foreach (var raw in value.Trim())
        {
            var c = raw switch
            {
                '\u064A' or '\u0649' => '\u06CC', // Arabic yeh / alef maksura -> Persian yeh
                '\u0643' => '\u06A9',             // Arabic kaf -> Persian kaf
                '\u0629' or '\u06C0' => '\u0647', // teh marbuta / heh with yeh above -> heh
                >= '\u06F0' and <= '\u06F9' => (char)('0' + (raw - '\u06F0')), // Persian digits
                >= '\u0660' and <= '\u0669' => (char)('0' + (raw - '\u0660')), // Arabic-Indic digits
                _ => raw
            };

            // Zero-width marks, direction marks and the tatweel do not count.
            if (c is '\u200C' or '\u200D' or '\u200E' or '\u200F' or '\u0640')
            {
                continue;
            }

            if (char.IsWhiteSpace(c))
            {
                if (!lastWasSpace)
                {
                    builder.Append(' ');
                }

                lastWasSpace = true;
                continue;
            }

            lastWasSpace = false;
            builder.Append(char.ToLowerInvariant(c));
        }

        return builder.ToString();
    }

    /// <summary>
    /// Items whose text starts with the typed text come first, then those that merely contain it;
    /// the original order is kept inside each group. An empty query returns everything.
    /// </summary>
    public static IReadOnlyList<DropdownItem> Filter(IEnumerable<DropdownItem> items, string? query)
    {
        ArgumentNullException.ThrowIfNull(items);
        var all = items.ToList();
        var needle = Normalize(query);
        if (needle.Length == 0)
        {
            return all;
        }

        var starts = new List<DropdownItem>();
        var contains = new List<DropdownItem>();
        foreach (var item in all)
        {
            var text = Normalize(item.Text);
            if (text.StartsWith(needle, StringComparison.Ordinal))
            {
                starts.Add(item);
            }
            else if (text.Contains(needle, StringComparison.Ordinal))
            {
                contains.Add(item);
            }
        }

        starts.AddRange(contains);
        return starts;
    }
}
