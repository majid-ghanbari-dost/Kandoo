namespace Kandoo.App;

using System.Text;

/// <summary>
/// M-028 §3 (PO ruling 2026-12-07) product-identity normalisation — the same rules the
/// Hub applies (product name + type + colour + custom-field values; price/quantity/digit
/// tag/barcode/groups are NOT identity). Applied on the phone before submit so the client
/// compares and stores what the ruling calls «کالای یکسان»:
///   - trim surrounding whitespace and collapse inner runs of spaces;
///   - Arabic yeh/kaf (ي/ك) become Persian yeh/kaf (ی/ک);
///   - digits unify to Persian ۰-۹ (ASCII 0-9 and Arabic-Indic ٠-٩ included).
/// Pure functions on plain strings so the net8.0 app-tests can pin the behavior.
/// </summary>
public static class ProductIdentityNormalizer
{
    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        var builder = new StringBuilder(value.Length);
        var previousWasSpace = false;
        foreach (var ch in value.Trim())
        {
            char mapped = ch switch
            {
                'ي' or 'ئ' => 'ی', // Arabic yeh -> Persian yeh
                'ك' => 'ک',        // Arabic kaf -> Persian kaf
                '0' or '٠' => '۰',
                '1' or '١' => '۱',
                '2' or '٢' => '۲',
                '3' or '٣' => '۳',
                '4' or '٤' => '۴',
                '5' or '٥' => '۵',
                '6' or '٦' => '۶',
                '7' or '٧' => '۷',
                '8' or '٨' => '۸',
                '9' or '٩' => '۹',
                _ => ch
            };

            if (char.IsWhiteSpace(mapped))
            {
                if (!previousWasSpace)
                {
                    builder.Append(' ');
                    previousWasSpace = true;
                }
                continue;
            }

            builder.Append(mapped);
            previousWasSpace = false;
        }

        return builder.ToString();
    }

    /// <summary>
    /// The identity key of a product: normalised name + type + colour + custom-field
    /// values, in that order. Price/quantity/tag/barcode/groups are deliberately absent
    /// (M-028 §3: they do not make two products the same product).
    /// </summary>
    public static string IdentityOf(
        string? name,
        string? type,
        string? color,
        IEnumerable<string?>? customFieldValues = null)
    {
        var parts = new List<string> { Normalize(name), Normalize(type), Normalize(color) };
        if (customFieldValues is not null)
            parts.AddRange(customFieldValues.Select(Normalize));
        return string.Join('\u001F', parts);
    }

    /// <summary>Digits-only input (digit tag) normalised to Persian digits.</summary>
    public static string NormalizeDigits(string? value) =>
        new(Normalize(value).Where(char.IsDigit).ToArray());
}
