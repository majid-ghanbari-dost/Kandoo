using System.Globalization;
using Kandoo.Core;

namespace Kandoo.HolooConnector;

public sealed record HolooProductExportEntry(
    string SourceProductCode,
    ProductRegistrationInput RegistrationInput,
    bool StockUnverified,
    decimal? HolooVisibleStock,
    StockVerificationResult PriceVerification,
    string OriginBadgeFa,
    string StockBadgeFa);

/// <summary>
/// Projects Holoo shadow-store products into validated Kandoo Core ProductRegistrationInput
/// payloads. Never trusts Holoo stock quantities into confirmed warehouse inventory without
/// physical verification; unverified products receive both UNCONFIRMED_STOCK and
/// operator_fields[stock_status=unconfirmed] matching Kandoo.App.ProductMapper and UX spec §5.2.
/// </summary>
public static class HolooProductCatalogExporter
{
    public static IReadOnlyList<HolooProductExportEntry> ExportProducts(
        HolooShadowStore shadowStore,
        int currencyMultiplier = 1,
        bool includeInactive = false)
    {
        ArgumentNullException.ThrowIfNull(shadowStore);
        return ExportProducts(shadowStore.Products, currencyMultiplier, includeInactive);
    }

    public static IReadOnlyList<HolooProductExportEntry> ExportProducts(
        IEnumerable<ShadowProduct> products,
        int currencyMultiplier = 1,
        bool includeInactive = false)
    {
        ArgumentNullException.ThrowIfNull(products);
        if (currencyMultiplier <= 0)
            throw new ArgumentOutOfRangeException(nameof(currencyMultiplier), "CurrencyMultiplier must be positive.");

        var entries = new List<HolooProductExportEntry>();
        foreach (var product in products
            .Where(static p => !p.IsDeleted)
            .Where(p => includeInactive || p.IsActive)
            .OrderBy(static p => p.ProductCode, StringComparer.OrdinalIgnoreCase))
        {
            var priceRes = HolooStockVerifier.MarkUnverified(
                product.ProductCode,
                product.ExplicitSalePrice,
                product.LastSoldPrice);
            var unitPriceRials = priceRes.EffectivePrice is > 0m
                ? checked((long)Math.Round(priceRes.EffectivePrice.Value * currencyMultiplier, MidpointRounding.AwayFromZero))
                : 0L;

            long? purchasePriceRials = product.BuyPrice is >= 0m
                ? checked((long)Math.Round(product.BuyPrice.Value * currencyMultiplier, MidpointRounding.AwayFromZero))
                : null;

            long initialStockMillis;
            string stockBadgeFa;
            string? spec;
            var opFields = new List<ProductOperatorField>();
            var isConfirmedStock = !product.StockUnverified && product.VerifiedStock is >= 0m;

            if (!isConfirmedStock)
            {
                initialStockMillis = 0L;
                stockBadgeFa = HolooConsentUiPolicy.UnconfirmedStockBadgeFa;
                spec = BuildSpecification(product, includeUnconfirmedMarker: true);

                opFields.Add(new ProductOperatorField("stock_status", "unconfirmed"));
                opFields.Add(new ProductOperatorField("stock_origin", HolooConsentUiPolicy.OriginBadgeFa));
                opFields.Add(new ProductOperatorField("holoo_product_code", product.ProductCode));
                if (product.HolooVisibleStock.HasValue)
                {
                    opFields.Add(new ProductOperatorField(
                        "holoo_visible_stock",
                        product.HolooVisibleStock.Value.ToString(CultureInfo.InvariantCulture)));
                }
            }
            else
            {
                var verifiedQty = product.VerifiedStock!.Value;
                initialStockMillis = verifiedQty > 0m
                    ? checked((long)Math.Round(verifiedQty * 1000m, MidpointRounding.AwayFromZero))
                    : 0L;
                stockBadgeFa = "تأییدشده";
                spec = BuildSpecification(product, includeUnconfirmedMarker: false);

                opFields.Add(new ProductOperatorField("stock_status", "confirmed"));
                opFields.Add(new ProductOperatorField("stock_origin", HolooConsentUiPolicy.OriginBadgeFa));
                opFields.Add(new ProductOperatorField("holoo_product_code", product.ProductCode));
            }

            opFields.Add(new ProductOperatorField("price_source", priceRes.PriceSource ?? "none"));
            if (!string.IsNullOrWhiteSpace(product.UnitName))
                opFields.Add(new ProductOperatorField("holoo_unit", product.UnitName.Trim()));

            var name = string.IsNullOrWhiteSpace(product.ProductName)
                ? $"کالای هلو ({product.ProductCode.Trim()})"
                : product.ProductName.Trim();

            var registration = new ProductRegistrationInput(
                Name: name,
                UnitPriceRials: unitPriceRials,
                InitialStockMillis: initialStockMillis,
                ProductId: $"holoo-{product.ProductCode.Trim()}",
                Category: string.IsNullOrWhiteSpace(product.MainGroupName) ? product.SubGroupName : product.MainGroupName,
                Specification: spec,
                OperatorFields: opFields,
                PurchasePriceRials: purchasePriceRials,
                GroupId: string.IsNullOrWhiteSpace(product.MainGroupCode) ? null : product.MainGroupCode.Trim())
                .Validate();

            entries.Add(new HolooProductExportEntry(
                product.ProductCode.Trim(),
                registration,
                !isConfirmedStock,
                product.HolooVisibleStock,
                priceRes,
                HolooConsentUiPolicy.OriginBadgeFa,
                stockBadgeFa));
        }

        return entries;
    }

    private static string? BuildSpecification(ShadowProduct product, bool includeUnconfirmedMarker)
    {
        var parts = new List<string>();
        if (includeUnconfirmedMarker)
            parts.Add("UNCONFIRMED_STOCK");
        if (!string.IsNullOrWhiteSpace(product.Model))
            parts.Add(product.Model.Trim());
        if (!string.IsNullOrWhiteSpace(product.CountryOfOrigin))
            parts.Add(product.CountryOfOrigin.Trim());
        if (!string.IsNullOrWhiteSpace(product.UnitName))
            parts.Add($"واحد: {product.UnitName.Trim()}");

        return parts.Count == 0 ? null : string.Join(" | ", parts);
    }
}
