using System.Globalization;
using System.Text;
using Kandoo.Core;

namespace Kandoo.App;

public enum ProductListFilter
{
    All,
    IncompletePrice,
    UnconfirmedStock,
    LowStock
}

public enum ProductBadgeKind
{
    ReadyForSale,
    IncompletePrice,
    UnconfirmedStock,
    Inactive
}

public sealed record ProductRow(
    string ProductId,
    string Name,
    string? GroupId,
    long UnitPriceRials,
    bool IsActive,
    long? ProductTagNumber = null,
    long? StockMillis = null,
    long? PurchasePriceRials = null,
    long Version = 1,
    string? Type = null,
    string? Color = null,
    IReadOnlyList<ProductOperatorField>? OperatorFields = null,
    bool StockUnconfirmed = false,
    string? Specification = null,
    string? Barcode = null)
{
    public const long LowStockThresholdMillis = 5_000;

    public string PriceDisplay => FormattableString.Invariant($"{UnitPriceRials:N0} ریال");
    public string TablePriceDisplay => UnitPriceRials > 0 ? PriceDisplay : "—";
    public string ActiveDisplay => IsActive ? "فعال" : "غیرفعال";

    /// <summary>M-028 §5: the digit tag is shown on every catalog row (Persian digits).</summary>
    public string TagDisplay => ProductTagNumber is { } tag
        ? $"تگ {ProductIdentityNormalizer.NormalizeDigits(tag.ToString())}"
        : "تگ —";

    /// <summary>M-028 §5: the barcode is shown on every catalog row when present.</summary>
    public string BarcodeDisplay => string.IsNullOrWhiteSpace(Barcode)
        ? "بارکد —"
        : $"بارکد {Barcode.Trim()}";
    public string GroupDisplay => GroupId is null ? "بدون گروه" : GroupId;

    public string CodeDisplay =>
        ProductTagNumber is long tag
            ? tag.ToString(CultureInfo.InvariantCulture)
            : !string.IsNullOrWhiteSpace(Barcode)
                ? Barcode!
                : ProductId;

    public string StockDisplay => HubConnectionResolver.FormatQuantityMillis(StockMillis);

    public string VariantSubtitle => FormatVariantSubtitle(null);

    public bool HasVariantSubtitle => !string.IsNullOrWhiteSpace(VariantSubtitle);

    public string FormatVariantSubtitle(IReadOnlyDictionary<string, string>? groupNamesById)
    {
        var parts = new List<string>(3);
        if (!string.IsNullOrWhiteSpace(Type))
        {
            parts.Add(Type!);
        }

        if (!string.IsNullOrWhiteSpace(Color))
        {
            parts.Add(Color!);
        }

        if (!string.IsNullOrWhiteSpace(GroupId))
        {
            var groupText = GroupId!.Trim();
            if (groupNamesById is not null &&
                groupNamesById.TryGetValue(groupText, out var resolvedGroupName) &&
                !string.IsNullOrWhiteSpace(resolvedGroupName))
            {
                parts.Add(resolvedGroupName.Trim());
            }
            else if (!IsTechnicalGroupId(groupText))
            {
                parts.Add(groupText);
            }
        }

        return string.Join(" · ", parts);
    }

    private static bool IsTechnicalGroupId(string value) =>
        Guid.TryParse(value, out _) ||
        value.StartsWith("grp-", StringComparison.OrdinalIgnoreCase);

    public bool IsIncompletePrice => UnitPriceRials <= 0;

    public bool IsLowStock =>
        IsActive &&
        !StockUnconfirmed &&
        StockMillis is long millis &&
        millis <= LowStockThresholdMillis;

    public bool CanSell => IsActive && UnitPriceRials > 0;

    public ProductBadgeKind BadgeKind =>
        !IsActive
            ? ProductBadgeKind.Inactive
            : IsIncompletePrice
                ? ProductBadgeKind.IncompletePrice
                : StockUnconfirmed
                    ? ProductBadgeKind.UnconfirmedStock
                    : ProductBadgeKind.ReadyForSale;

    public string StatusBadgeText => BadgeKind switch
    {
        ProductBadgeKind.IncompletePrice => "قیمت ناقص",
        ProductBadgeKind.UnconfirmedStock => "موجودی تأییدنشده",
        ProductBadgeKind.Inactive => "غیرفعال",
        _ => "آماده فروش"
    };

    public string StatusBadgeHex => BadgeKind switch
    {
        ProductBadgeKind.IncompletePrice => "#9A3B0A",
        ProductBadgeKind.UnconfirmedStock => "#6B5A3E",
        ProductBadgeKind.Inactive => "#6B5A3E",
        _ => "#256B43"
    };
}

public static class ProductCatalogFilter
{
    public static IReadOnlyList<ProductRow> Apply(
        IReadOnlyList<ProductRow> source,
        ProductListFilter filter,
        string? searchQuery = null,
        IReadOnlyDictionary<string, string>? groupNamesById = null)
    {
        ArgumentNullException.ThrowIfNull(source);

        IEnumerable<ProductRow> query = source;
        query = filter switch
        {
            ProductListFilter.IncompletePrice => query.Where(row => row.IsIncompletePrice),
            ProductListFilter.UnconfirmedStock => query.Where(row => row.StockUnconfirmed),
            ProductListFilter.LowStock => query.Where(row => row.IsLowStock),
            _ => query
        };

        var normalizedSearch = NormalizeSearchPhrase(searchQuery);
        if (!string.IsNullOrEmpty(normalizedSearch))
        {
            var spacelessSearch = normalizedSearch.Replace(" ", string.Empty, StringComparison.Ordinal);
            query = query.Where(row => MatchesSearch(row, normalizedSearch, spacelessSearch, groupNamesById));
        }

        return query.ToArray();
    }

    private static bool MatchesSearch(
        ProductRow row,
        string normalizedQuery,
        string spacelessQuery,
        IReadOnlyDictionary<string, string>? groupNamesById)
    {
        string? resolvedGroupName = null;
        if (!string.IsNullOrWhiteSpace(row.GroupId) &&
            groupNamesById is not null &&
            groupNamesById.TryGetValue(row.GroupId!.Trim(), out var mappedGroup))
        {
            resolvedGroupName = mappedGroup;
        }

        return ContainsNormalized(row.Name, normalizedQuery, spacelessQuery) ||
               ContainsNormalized(row.CodeDisplay, normalizedQuery, spacelessQuery) ||
               ContainsNormalized(row.ProductId, normalizedQuery, spacelessQuery) ||
               ContainsNormalized(row.Type, normalizedQuery, spacelessQuery) ||
               ContainsNormalized(row.Color, normalizedQuery, spacelessQuery) ||
               ContainsNormalized(row.Barcode, normalizedQuery, spacelessQuery) ||
               ContainsNormalized(resolvedGroupName, normalizedQuery, spacelessQuery);
    }

    private static bool ContainsNormalized(string? candidate, string normalizedQuery, string spacelessQuery)
    {
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return false;
        }

        var normalizedCandidate = NormalizeSearchPhrase(candidate);
        if (normalizedCandidate.Contains(normalizedQuery, StringComparison.Ordinal))
        {
            return true;
        }

        return spacelessQuery.Length >= 2 &&
               normalizedCandidate.Replace(" ", string.Empty, StringComparison.Ordinal)
                   .Contains(spacelessQuery, StringComparison.Ordinal);
    }

    private static string NormalizeSearchPhrase(string? text)
    {
        var raw = HubConnectionResolver.NormalizeSearchDigits(text);
        if (string.IsNullOrEmpty(raw))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(raw.Length);
        var previousWasSpace = false;
        foreach (var ch in raw)
        {
            if (ch is '\u200C' or '\u200E' or '\u200F' || char.IsWhiteSpace(ch))
            {
                if (builder.Length > 0 && !previousWasSpace)
                {
                    builder.Append(' ');
                    previousWasSpace = true;
                }

                continue;
            }

            previousWasSpace = false;
            builder.Append(ch);
        }

        if (builder.Length > 0 && builder[^1] == ' ')
        {
            builder.Length--;
        }

        return builder.ToString();
    }
}

public interface IProductDataSource
{
    Task<IReadOnlyList<ProductRow>> LoadProductsAsync(string? groupId, CancellationToken cancellationToken = default);
}
