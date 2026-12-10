namespace Kandoo.Core;

/// <summary>
/// M-028 §3 (PO ruling 2026-12-06): a different colour is a different product. Two products are the
/// same only when the name, the type, the colour and every custom-field value are equal after
/// normalisation (trim, Arabic yeh/kaf to the Persian letters, Persian and Arabic-Indic digits to
/// ASCII, collapsed whitespace, case-folded). Price, quantity, digit tag, barcode and group are NOT
/// part of the identity, so two coloured variants of one balloon are two products.
/// </summary>
public static class ProductIdentity
{
    private const char Separator = '\u001F';

    /// <summary>Identity key of one product; equal keys mean the same product in the same store.</summary>
    public static string Key(
        string? name,
        string? type,
        string? color,
        IReadOnlyList<ProductOperatorField>? operatorFields = null)
    {
        var parts = new List<string>(4 + (operatorFields?.Count ?? 0))
        {
            NormalizeText(name),
            NormalizeText(type),
            NormalizeText(color)
        };

        if (operatorFields is not null)
        {
            foreach (var field in operatorFields)
            {
                // Field ORDER is significant for an operator field row, so the values stay in order.
                parts.Add(NormalizeText(field?.Value));
            }
        }

        return string.Join(Separator, parts);
    }

    /// <summary>
    /// Comparison form for one identity part. Unlike <see cref="ProductNameNormalizer.Normalize"/>
    /// this never throws: an absent type or colour is an empty part, which keeps «no colour» equal
    /// only to «no colour».
    /// </summary>
    public static string NormalizeText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var mapped = new System.Text.StringBuilder(value.Length);
        foreach (var character in value)
        {
            mapped.Append(character switch
            {
                >= '\u0660' and <= '\u0669' => (char)('0' + (character - '\u0660')), // Arabic-Indic digits
                >= '\u06F0' and <= '\u06F9' => (char)('0' + (character - '\u06F0')), // Persian digits
                _ => character
            });
        }

        // The name normaliser already folds ي/ك, ZWNJ, whitespace runs and case.
        return ProductNameNormalizer.Normalize(mapped.ToString());
    }
}
