using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Kandoo.Core;

namespace Kandoo.HolooConnector;

public sealed record HolooReviewImportOptions(
    Guid StoreId,
    Guid DeviceId,
    int MaxRecentInvoices = 50,
    string? SinceInvoiceDate = null,
    int CurrencyMultiplier = 1,
    bool SkipAlreadyImported = true,
    string EngineVersion = "holoo-connector-v1");

public sealed record HolooInvoiceProvenance(
    string SourceKind,
    string OriginBadgeFa,
    string SchemaVersion,
    string SourceInvoiceCode,
    string? SourceInvoiceType,
    string? SourceInvoiceDate,
    string? SourceCustomerCode,
    string? SourceCustomerName,
    string? CustomerPhoneResolved,
    decimal? SourceTotalAmount,
    decimal? SourceDiscountAmount,
    bool IsImportedReadOnly,
    DateTimeOffset ImportedAt);

public sealed record HolooImportedReviewInvoice(
    string InvoiceCode,
    string ReviewId,
    string CanonicalSha256,
    string CanonicalInvoiceJson,
    ReviewQueueEntity ConsumedReview,
    HolooInvoiceProvenance Provenance,
    IReadOnlyList<string> AttentionSummaries);

public sealed record HolooReviewImportBatch(
    IReadOnlyList<HolooImportedReviewInvoice> ImportedInvoices,
    int SkippedDeletedCount,
    int SkippedNonSaleCount,
    int SkippedEmptyItemsCount,
    int SkippedAlreadyImportedCount,
    int SkippedBeforeSinceDateCount);

/// <summary>
/// Converts recent non-deleted Holoo sale invoices from a shadow store into strict E-11
/// canonical_invoice_v0 Mode-B review payloads verified via CanonicalInvoiceConsumer, carrying
/// explicit Holoo provenance and never auto-issuing Kandoo display numbers or affecting inventory.
/// </summary>
public static class HolooInvoiceReviewImporter
{
    private static readonly JsonSerializerOptions CompactOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = false,
    };

    public static HolooReviewImportBatch PrepareRecentInvoicesForReview(
        HolooShadowStore shadowStore,
        HolooReviewImportOptions options,
        SqliteHolooShadowStore? idempotencyStore = null,
        DateTimeOffset? now = null)
    {
        ArgumentNullException.ThrowIfNull(shadowStore);
        ArgumentNullException.ThrowIfNull(options);
        ValidateOptions(options);

        var importedAt = now ?? DateTimeOffset.UtcNow;
        var customersByCode = shadowStore.Customers
            .Where(static c => !string.IsNullOrWhiteSpace(c.CustomerCode))
            .GroupBy(static c => c.CustomerCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(static g => g.Key, static g => g.First(), StringComparer.OrdinalIgnoreCase);

        var productsByCode = shadowStore.Products
            .Where(static p => !string.IsNullOrWhiteSpace(p.ProductCode))
            .GroupBy(static p => p.ProductCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(static g => g.Key, static g => g.First(), StringComparer.OrdinalIgnoreCase);

        var skippedDeleted = 0;
        var skippedNonSale = 0;
        var skippedEmpty = 0;
        var skippedAlreadyImported = 0;
        var skippedBeforeSince = 0;

        var candidates = new List<ShadowInvoice>();
        foreach (var inv in shadowStore.Invoices)
        {
            if (inv.IsDeleted)
            {
                skippedDeleted++;
                continue;
            }

            if (!HolooPriceResolver.IsSaleLikeInvoiceType(inv.InvoiceType))
            {
                skippedNonSale++;
                continue;
            }

            if (inv.Items.Count == 0)
            {
                skippedEmpty++;
                continue;
            }

            if (!string.IsNullOrWhiteSpace(options.SinceInvoiceDate) &&
                !string.IsNullOrWhiteSpace(inv.InvoiceDate) &&
                HolooDateUtil.CompareTimestamps(inv.InvoiceDate, options.SinceInvoiceDate) < 0)
            {
                skippedBeforeSince++;
                continue;
            }

            candidates.Add(inv);
        }

        var ordered = candidates
            .OrderByDescending(static i => i.InvoiceDate ?? string.Empty, Comparer<string>.Create(HolooDateUtil.CompareTimestamps))
            .ThenByDescending(static i => i.InvoiceCode, StringComparer.OrdinalIgnoreCase);

        var results = new List<HolooImportedReviewInvoice>();
        foreach (var inv in ordered)
        {
            if (results.Count >= options.MaxRecentInvoices)
                break;

            if (options.SkipAlreadyImported &&
                idempotencyStore is not null &&
                idempotencyStore.HasInvoiceReviewImport(options.StoreId, inv.InvoiceCode))
            {
                skippedAlreadyImported++;
                continue;
            }

            customersByCode.TryGetValue(inv.CustomerCode ?? string.Empty, out var customer);
            var converted = BuildReviewInvoice(inv, customer, productsByCode, options, importedAt);
            results.Add(converted);
        }

        return new HolooReviewImportBatch(
            results,
            skippedDeleted,
            skippedNonSale,
            skippedEmpty,
            skippedAlreadyImported,
            skippedBeforeSince);
    }

    public static void MarkImported(
        SqliteHolooShadowStore durableStore,
        Guid storeId,
        IEnumerable<HolooImportedReviewInvoice> imported)
    {
        ArgumentNullException.ThrowIfNull(durableStore);
        ArgumentNullException.ThrowIfNull(imported);

        foreach (var item in imported)
        {
            durableStore.RecordInvoiceReviewImport(new HolooInvoiceReviewImportRecord(
                storeId,
                item.InvoiceCode,
                item.ReviewId,
                item.CanonicalSha256,
                item.Provenance.SourceInvoiceDate,
                item.Provenance.SchemaVersion,
                item.Provenance.ImportedAt));
        }
    }

    private static HolooImportedReviewInvoice BuildReviewInvoice(
        ShadowInvoice inv,
        ShadowCustomer? customer,
        IReadOnlyDictionary<string, ShadowProduct> productsByCode,
        HolooReviewImportOptions options,
        DateTimeOffset importedAt)
    {
        var schemaVersion = string.IsNullOrWhiteSpace(inv.SchemaVersion) ? "H1-6" : inv.SchemaVersion.Trim();
        var identitySeed = $"holoo:{schemaVersion}:{inv.InvoiceCode.Trim()}";
        var invoiceId = DeterministicGuidString($"invoice:{options.StoreId:N}:{identitySeed}");
        var operationId = $"holoo-import:{inv.InvoiceCode.Trim()}";
        var publicToken = DeterministicPublicToken($"{options.StoreId:N}:{identitySeed}");
        var deviceIdStr = options.DeviceId.ToString("D");
        var storeIdStr = options.StoreId.ToString("D");

        var attentionMap = new Dictionary<string, (string RawValue, List<string> Reasons)>(StringComparer.Ordinal);

        var (normalizedPhone, customerDisplayName, phoneProv, phoneAttention) = ResolveCustomerInfo(inv, customer);
        if (!string.IsNullOrWhiteSpace(phoneAttention))
            AddAttention(attentionMap, "customer.phone", normalizedPhone == "+980000000000" ? "" : normalizedPhone, phoneAttention);

        var lineItemsNode = new JsonArray();
        var lineProvenanceNode = new JsonArray();
        long subtotal = 0;

        for (var i = 0; i < inv.Items.Count; i++)
        {
            var item = inv.Items[i];
            productsByCode.TryGetValue(item.ProductCode, out var product);

            string productName;
            string productNameProv;
            if (!string.IsNullOrWhiteSpace(product?.ProductName))
            {
                productName = product.ProductName.Trim();
                productNameProv = "untrusted";
            }
            else
            {
                productName = $"کالای هلو ({item.ProductCode.Trim()})";
                productNameProv = "unavailable";
                AddAttention(attentionMap, $"line_items/{i}/product_name", item.ProductCode, "HOLOO_PRODUCT_NAME_MISSING");
            }

            long qtyMillis;
            string qtyProv;
            if (item.Quantity is > 0m)
            {
                qtyMillis = Math.Max(1L, (long)Math.Round(item.Quantity.Value * 1000m, MidpointRounding.AwayFromZero));
                qtyProv = "untrusted";
            }
            else
            {
                qtyMillis = 1000L;
                qtyProv = "unavailable";
                AddAttention(attentionMap, $"line_items/{i}/quantity_millis",
                    item.Quantity?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                    "HOLOO_QUANTITY_MISSING_OR_INVALID");
            }

            long unitPrice;
            string unitPriceProv;
            if (item.UnitPrice is >= 0m)
            {
                unitPrice = checked((long)Math.Round(item.UnitPrice.Value * options.CurrencyMultiplier, MidpointRounding.AwayFromZero));
                unitPriceProv = "untrusted";
            }
            else
            {
                unitPrice = 0L;
                unitPriceProv = "unavailable";
                AddAttention(attentionMap, $"line_items/{i}/unit_price",
                    item.UnitPrice?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                    "HOLOO_UNIT_PRICE_MISSING_OR_NEGATIVE");
            }

            long lineTotal;
            string lineTotalProv;
            if (item.Quantity is > 0m && item.UnitPrice is >= 0m)
            {
                var gross = item.Quantity.Value * item.UnitPrice.Value * options.CurrencyMultiplier;
                var lineDiscount = (item.LineDiscountAmount ?? 0m) * options.CurrencyMultiplier;
                if (lineDiscount < 0m)
                    lineDiscount = 0m;

                if (lineDiscount > gross)
                {
                    lineTotal = 0L;
                    lineTotalProv = "untrusted";
                    AddAttention(
                        attentionMap,
                        $"line_items/{i}/line_total",
                        lineDiscount.ToString(CultureInfo.InvariantCulture),
                        "HOLOO_LINE_DISCOUNT_EXCEEDS_GROSS");
                }
                else
                {
                    var net = gross - lineDiscount;
                    lineTotal = checked((long)Math.Round(net, MidpointRounding.AwayFromZero));
                    lineTotalProv = "derived";
                }
            }
            else
            {
                lineTotal = 0L;
                lineTotalProv = "unavailable";
                AddAttention(attentionMap, $"line_items/{i}/line_total", "", "HOLOO_LINE_TOTAL_UNAVAILABLE");
            }

            subtotal = checked(subtotal + lineTotal);

            lineItemsNode.Add(new JsonObject
            {
                ["product_name"] = productName,
                ["quantity_millis"] = qtyMillis,
                ["unit_price"] = unitPrice,
                ["line_total"] = lineTotal,
            });

            lineProvenanceNode.Add(new JsonObject
            {
                ["product_name"] = productNameProv,
                ["quantity_millis"] = qtyProv,
                ["unit_price"] = unitPriceProv,
                ["line_total"] = lineTotalProv,
            });
        }

        long discountRials = 0;
        if (inv.DiscountAmount is > 0m)
            discountRials = checked((long)Math.Round(inv.DiscountAmount.Value * options.CurrencyMultiplier, MidpointRounding.AwayFromZero));

        long payable;
        string payableProv;
        if (inv.TotalAmount is >= 0m)
        {
            payable = checked((long)Math.Round(inv.TotalAmount.Value * options.CurrencyMultiplier, MidpointRounding.AwayFromZero));
            payableProv = "untrusted";
        }
        else
        {
            payable = Math.Max(0L, subtotal - discountRials);
            payableProv = "derived";
        }

        if (payable != subtotal)
        {
            AddAttention(
                attentionMap,
                "summary/payable",
                payable.ToString(CultureInfo.InvariantCulture),
                $"HOLOO_PAYABLE_SUBTOTAL_DIFF: subtotal={subtotal}, holoo_discount={discountRials}");
        }

        var summaryNode = new JsonObject
        {
            ["subtotal"] = subtotal,
            ["extra_amounts"] = new JsonObject(),
            ["payable"] = payable,
        };

        if (discountRials > 0)
        {
            summaryNode["discount_lines"] = new JsonArray
            {
                new JsonObject
                {
                    ["label"] = "تخفیف فاکتور هلو",
                    ["amount"] = -discountRials,
                    ["provenance"] = "untrusted",
                },
            };
        }

        var attentionArray = new JsonArray();
        var attentionSummaries = new List<string>(attentionMap.Count);
        foreach (var (field, entry) in attentionMap)
        {
            var reasonJoined = string.Join("; ", entry.Reasons.Distinct(StringComparer.Ordinal));
            attentionArray.Add(new JsonObject
            {
                ["field"] = field,
                ["raw_value"] = entry.RawValue,
                ["reason"] = reasonJoined,
            });
            attentionSummaries.Add($"{field}: {reasonJoined}");
        }

        var printedDate = string.IsNullOrWhiteSpace(inv.InvoiceDate) ? null : inv.InvoiceDate.Trim();
        var importedAtIso = importedAt.ToString("O", CultureInfo.InvariantCulture);

        var root = new JsonObject
        {
            ["schema_version"] = "0",
            ["mode"] = "B",
            ["invoice_id"] = invoiceId,
            ["display_number"] = null,
            ["operation_id"] = operationId,
            ["device_id"] = deviceIdStr,
            ["public_token"] = publicToken,
            ["store_id"] = storeIdStr,
            ["customer"] = new JsonObject
            {
                ["phone"] = normalizedPhone,
                ["phone_status"] = "claimed",
            },
            ["state"] = "EXTRACTED",
            ["state_history"] = new JsonArray
            {
                new JsonObject
                {
                    ["from_state"] = "DRAFT",
                    ["to_state"] = "EXTRACTED",
                    ["operation_id"] = operationId,
                    ["device_id"] = deviceIdStr,
                },
            },
            ["line_items"] = lineItemsNode,
            ["summary"] = summaryNode,
            ["attention_cells"] = attentionArray,
            ["header"] = new JsonObject
            {
                ["captured_at"] = importedAtIso,
                ["printed_date"] = printedDate,
                ["printed_time"] = null,
                ["invoice_number"] = inv.InvoiceCode.Trim(),
            },
            ["provenance"] = new JsonObject
            {
                ["image_sha256"] = null,
                ["template_library_id"] = $"holoo:{schemaVersion}",
                ["engine_version"] = string.IsNullOrWhiteSpace(options.EngineVersion) ? "holoo-connector-v1" : options.EngineVersion.Trim(),
                ["fields"] = new JsonObject
                {
                    ["invoice_id"] = "derived",
                    ["display_number"] = "unavailable",
                    ["operation_id"] = "derived",
                    ["device_id"] = "native",
                    ["public_token"] = "derived",
                    ["store_id"] = "native",
                    ["customer"] = new JsonObject
                    {
                        ["phone"] = phoneProv,
                        ["phone_status"] = phoneProv == "unavailable" ? "unavailable" : "untrusted",
                    },
                    ["line_items"] = lineProvenanceNode,
                    ["summary"] = new JsonObject
                    {
                        ["subtotal"] = "derived",
                        ["extra_amounts"] = new JsonObject(),
                        ["payable"] = payableProv,
                    },
                    ["header"] = new JsonObject
                    {
                        ["captured_at"] = "derived",
                        ["printed_date"] = printedDate is null ? "unavailable" : "untrusted",
                        ["printed_time"] = "unavailable",
                        ["invoice_number"] = "untrusted",
                    },
                },
            },
        };

        var canonicalJson = root.ToJsonString(CompactOptions);
        var consumed = CanonicalInvoiceConsumer.ConsumeForReview(canonicalJson);
        var reviewId = CanonicalJson.Sha256Hex(consumed.Source);

        var provenance = new HolooInvoiceProvenance(
            SourceKind: "holoo_connector",
            OriginBadgeFa: HolooConsentUiPolicy.OriginBadgeFa,
            SchemaVersion: schemaVersion,
            SourceInvoiceCode: inv.InvoiceCode.Trim(),
            SourceInvoiceType: inv.InvoiceType,
            SourceInvoiceDate: printedDate,
            SourceCustomerCode: inv.CustomerCode,
            SourceCustomerName: customerDisplayName,
            CustomerPhoneResolved: phoneProv == "unavailable" ? null : normalizedPhone,
            SourceTotalAmount: inv.TotalAmount,
            SourceDiscountAmount: inv.DiscountAmount,
            IsImportedReadOnly: true,
            ImportedAt: importedAt);

        return new HolooImportedReviewInvoice(
            inv.InvoiceCode.Trim(),
            reviewId,
            reviewId,
            canonicalJson,
            consumed,
            provenance,
            attentionSummaries);
    }

    private static (string Phone, string? CustomerName, string PhoneProv, string? AttentionReason) ResolveCustomerInfo(
        ShadowInvoice inv,
        ShadowCustomer? customer)
    {
        string? name = null;
        if (customer is not null)
        {
            var fullName = string.Join(" ", new[] { customer.CustomerName, customer.CustomerFamily }
                .Where(static s => !string.IsNullOrWhiteSpace(s))
                .Select(static s => s!.Trim()));
            name = string.IsNullOrWhiteSpace(fullName) ? null : fullName;

            var candidatePhones = new List<string?> { customer.Mobile, customer.Phone };
            candidatePhones.AddRange(customer.AdditionalPhones);

            foreach (var candidate in candidatePhones)
            {
                if (TryNormalizeIranPhone(candidate, out var normalized))
                    return (normalized, name, "untrusted", "HOLOO_CUSTOMER_PHONE_UNVERIFIED");
            }
        }

        return (
            "+980000000000",
            name ?? (string.IsNullOrWhiteSpace(inv.CustomerCode) ? null : $"مشتری هلو ({inv.CustomerCode})"),
            "unavailable",
            "OPERATOR_PHONE_REQUIRED");
    }

    private static readonly char[] PhoneCandidateSeparators = ['/', '\\', '|', ',', '،', ';', '\n', '\r', '\t'];

    internal static bool TryNormalizeIranPhone(string? raw, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        var normalizedRaw = HolooDateUtil.NormalizeDigits(raw);
        var segments = normalizedRaw.Split(
            PhoneCandidateSeparators,
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        foreach (var segment in segments)
        {
            if (TryNormalizeSinglePhone(segment, out normalized))
                return true;
        }

        return false;
    }

    private static bool TryNormalizeSinglePhone(string segment, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(segment))
            return false;

        var trimmed = segment.Trim();
        var digits = new string(trimmed.Where(char.IsDigit).ToArray());
        if (digits.Length < 8)
            return false;

        string candidateDigits;
        if (trimmed.StartsWith('+'))
        {
            if (digits.StartsWith('0'))
                return false;

            candidateDigits = StripIranTrunkZero(digits);
        }
        else if (digits.StartsWith("00", StringComparison.Ordinal) && digits.Length >= 10)
        {
            var intlDigits = digits[2..];
            if (intlDigits.StartsWith('0'))
                return false;

            candidateDigits = StripIranTrunkZero(intlDigits);
        }
        else if (digits.StartsWith("98", StringComparison.Ordinal) && digits.Length >= 11)
        {
            candidateDigits = StripIranTrunkZero(digits);
        }
        else if (digits.StartsWith('0') && digits.Length is >= 9 and <= 11)
        {
            candidateDigits = "98" + digits[1..];
        }
        else if (!digits.StartsWith('0') && digits.Length is >= 8 and <= 10)
        {
            candidateDigits = "98" + digits;
        }
        else
        {
            return false;
        }

        if (candidateDigits.Length is < 8 or > 15 || candidateDigits[0] == '0')
            return false;
        if (candidateDigits.StartsWith("98", StringComparison.Ordinal) &&
            (candidateDigits.Length is < 10 or > 12 || candidateDigits[2] == '0'))
        {
            return false;
        }

        try
        {
            normalized = PhoneNormalizer.Normalize("+" + candidateDigits);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static string StripIranTrunkZero(string intlDigits) =>
        intlDigits.StartsWith("980", StringComparison.Ordinal) && intlDigits.Length >= 11
            ? "98" + intlDigits[3..]
            : intlDigits;

    private static void ValidateOptions(HolooReviewImportOptions options)
    {
        if (options.StoreId == Guid.Empty)
            throw new ArgumentException("StoreId is required.", nameof(options));
        if (options.DeviceId == Guid.Empty)
            throw new ArgumentException("DeviceId is required.", nameof(options));
        if (options.MaxRecentInvoices <= 0)
            throw new ArgumentOutOfRangeException(nameof(options), "MaxRecentInvoices must be positive.");
        if (options.CurrencyMultiplier <= 0)
            throw new ArgumentOutOfRangeException(nameof(options), "CurrencyMultiplier must be positive.");
    }

    private static void AddAttention(
        Dictionary<string, (string RawValue, List<string> Reasons)> map,
        string field,
        string rawValue,
        string reason)
    {
        if (!map.TryGetValue(field, out var entry))
        {
            entry = (rawValue, new List<string>());
            map[field] = entry;
        }
        else if (string.IsNullOrEmpty(entry.RawValue) && !string.IsNullOrEmpty(rawValue))
        {
            map[field] = (rawValue, entry.Reasons);
        }

        entry.Reasons.Add(reason);
    }

    private static string DeterministicGuidString(string seed)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(seed));
        var guidBytes = new byte[16];
        Array.Copy(hash, guidBytes, 16);
        guidBytes[6] = (byte)((guidBytes[6] & 0x0F) | 0x50);
        guidBytes[8] = (byte)((guidBytes[8] & 0x3F) | 0x80);
        return new Guid(guidBytes).ToString("D");
    }

    private static string DeterministicPublicToken(string seed)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"token:{seed}"));
        return Convert.ToBase64String(hash)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }
}
