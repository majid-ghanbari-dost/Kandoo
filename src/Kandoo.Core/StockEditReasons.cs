namespace Kandoo.Core;

/// <summary>
/// M-028 §7 (PO ruling 2026-12-06): changing the quantity while editing a product no longer demands
/// a typed reason and never interrupts. A reason stays OPTIONAL with quick choices, and the Hub
/// always records the change (who, when, old and new value) with these sources. Records stay
/// append-only: an edit appends an inventory event, it never rewrites history.
/// </summary>
public static class StockEditReasons
{
    /// <summary>No reason picked: the automatic source of a manual edit.</summary>
    public const string ManualEdit = "PRODUCT_STOCK_EDIT";

    /// <summary>«ورود کالا» — the store received stock.</summary>
    public const string Receipt = "STOCK_RECEIPT";

    /// <summary>«شمارش انبار» — a physical count.</summary>
    public const string Count = "STOCK_COUNT";

    /// <summary>«خرابی» — damaged stock.</summary>
    public const string Damage = "STOCK_DAMAGE";

    /// <summary>«اصلاح اشتباه» — correcting a mistake.</summary>
    public const string Correction = "STOCK_CORRECTION";

    /// <summary>The quick choices offered next to the quantity field, in this order.</summary>
    public static readonly IReadOnlyList<(string Code, string Label)> Choices = new[]
    {
        (Receipt, "ورود کالا"),
        (Count, "شمارش انبار"),
        (Damage, "خرابی"),
        (Correction, "اصلاح اشتباه")
    };

    public static bool TryMap(string? code, out string reason)
    {
        reason = ManualEdit;
        if (string.IsNullOrWhiteSpace(code))
        {
            return true;
        }

        var trimmed = code.Trim();
        foreach (var (candidate, _) in Choices)
        {
            if (string.Equals(candidate, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                reason = candidate;
                return true;
            }
        }

        return false;
    }
}
