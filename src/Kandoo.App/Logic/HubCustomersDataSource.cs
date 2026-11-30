using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Kandoo.Core;

namespace Kandoo.App;

public enum CustomerDataOrigin
{
    HubCustomersEndpoint,
    HubInvoicesProjection,
    HubEndpointUnavailable,
    SyntheticPreview
}

public sealed record CustomerInvoiceSummary(
    string InvoiceNumber,
    long AmountRials,
    string? Status = null)
{
    public string AmountDisplay => FormattableString.Invariant($"{AmountRials:N0} ریال");
}

/// <summary>Customer row for display in the master table and detail side panel.</summary>
public sealed record CustomerRow(
    string CustomerId,
    string Name,
    string Phone,
    long TotalPurchasesRials,
    long OutstandingRials = 0,
    IReadOnlyList<CustomerInvoiceSummary>? RecentInvoices = null,
    bool IsSyntheticDemo = false,
    string? OldestUnpaidDate = null)
{
    public string TotalDisplay => FormattableString.Invariant($"{TotalPurchasesRials:N0} ریال");
    public string OutstandingDisplay => FormattableString.Invariant($"{OutstandingRials:N0} ریال");
    public string OldestUnpaidDisplay => string.IsNullOrWhiteSpace(OldestUnpaidDate) ? "ثبت نشده" : OldestUnpaidDate!;
    public IReadOnlyList<CustomerInvoiceSummary> Invoices =>
        RecentInvoices ?? Array.Empty<CustomerInvoiceSummary>();
}

public sealed record CustomerDirectoryResult(
    IReadOnlyList<CustomerRow> Customers,
    CustomerDataOrigin Origin,
    string? StatusNote = null);

/// <summary>Data source for customer directory operations against the Hub.</summary>
public sealed class HubCustomersDataSource
{
    public const int DefaultPageLimit = 100;
    public const int MaxPaginationPages = 50;

    private readonly HttpClient _client;
    private readonly HubConnectionSettings _settings;
    private readonly string _baseUrl;

    public HubCustomersDataSource(HttpClient client, HubConnectionSettings settings)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _baseUrl = HubApiUtilities.ValidatedBaseUrl(settings);
    }

    public async Task<IReadOnlyList<CustomerRow>> LoadCustomersAsync(
        CancellationToken cancellationToken = default)
    {
        var (rows, found) = await TryLoadAllCustomersPagesAsync(throwOnNotFound: true, cancellationToken);
        return found ? rows : Array.Empty<CustomerRow>();
    }

    /// <summary>
    /// Queries <c>/customers</c> first (following <c>next_cursor</c> pages); if that route is not
    /// registered on the Hub (HTTP 404), falls back to aggregating customers across all <c>/invoices</c>
    /// pages (C-99). If neither read route is available yet, returns
    /// <see cref="CustomerDataOrigin.HubEndpointUnavailable"/> honestly without inventing data.
    /// </summary>
    public async Task<CustomerDirectoryResult> LoadDirectoryAsync(
        CancellationToken cancellationToken = default)
    {
        var (customerRows, customersFound) = await TryLoadAllCustomersPagesAsync(throwOnNotFound: false, cancellationToken);
        if (customersFound)
        {
            return new CustomerDirectoryResult(
                customerRows,
                CustomerDataOrigin.HubCustomersEndpoint);
        }

        var invoiceDocuments = new List<JsonDocument>();
        try
        {
            var seenCursors = new HashSet<string>(StringComparer.Ordinal);
            string? cursor = null;

            for (var page = 0; page < MaxPaginationPages; page++)
            {
                var query = string.IsNullOrEmpty(cursor)
                    ? $"?limit={DefaultPageLimit}"
                    : $"?limit={DefaultPageLimit}&cursor={Uri.EscapeDataString(cursor)}";
                using var invoicesRequest = new HttpRequestMessage(
                    HttpMethod.Get, $"{_baseUrl}/v1/stores/{_settings.StoreId:D}/invoices{query}");
                HubApiUtilities.Authorize(invoicesRequest, _settings);
                using var invoicesResponse = await _client.SendAsync(invoicesRequest, cancellationToken);
                if (page == 0 && invoicesResponse.StatusCode == HttpStatusCode.NotFound)
                {
                    return new CustomerDirectoryResult(
                        Array.Empty<CustomerRow>(),
                        CustomerDataOrigin.HubEndpointUnavailable,
                        "مسیر خواندن مشتری‌ها در هاب هنوز فعال نیست (HTTP 404). برای بررسی چیدمان می‌توانید پیش‌نمایش داده ساختگی را روشن کنید.");
                }

                if (!invoicesResponse.IsSuccessStatusCode)
                {
                    throw new InvalidOperationException(
                        $"Hub invoices fallback request failed with HTTP {(int)invoicesResponse.StatusCode}.");
                }

                await using var stream = await invoicesResponse.Content.ReadAsStreamAsync(cancellationToken);
                var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
                invoiceDocuments.Add(doc);

                var nextCursor = ReadNextCursor(doc.RootElement);
                if (string.IsNullOrEmpty(nextCursor) || !seenCursors.Add(nextCursor))
                {
                    break;
                }

                cursor = nextCursor;
            }

            var aggregated = CustomerMapper.AggregateFromInvoicePages(
                invoiceDocuments.Select(d => d.RootElement));
            return new CustomerDirectoryResult(
                aggregated,
                CustomerDataOrigin.HubInvoicesProjection,
                "فهرست مشتری‌ها از فاکتورهای ثبت‌شده در هاب استخراج شد.");
        }
        finally
        {
            foreach (var doc in invoiceDocuments)
            {
                doc.Dispose();
            }
        }
    }

    private async Task<(IReadOnlyList<CustomerRow> Rows, bool RouteAvailable)> TryLoadAllCustomersPagesAsync(
        bool throwOnNotFound,
        CancellationToken cancellationToken)
    {
        var allRows = new List<CustomerRow>();
        var seenCustomerIds = new HashSet<string>(StringComparer.Ordinal);
        var seenCursors = new HashSet<string>(StringComparer.Ordinal);
        string? cursor = null;

        for (var page = 0; page < MaxPaginationPages; page++)
        {
            var url = string.IsNullOrEmpty(cursor)
                ? $"{_baseUrl}/v1/stores/{_settings.StoreId:D}/customers"
                : $"{_baseUrl}/v1/stores/{_settings.StoreId:D}/customers?limit={DefaultPageLimit}&cursor={Uri.EscapeDataString(cursor)}";
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            HubApiUtilities.Authorize(request, _settings);
            using var response = await _client.SendAsync(request, cancellationToken);
            if (page == 0 && response.StatusCode == HttpStatusCode.NotFound && !throwOnNotFound)
            {
                return (Array.Empty<CustomerRow>(), false);
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new InvalidOperationException(
                    $"Hub customers request failed with HTTP {(int)response.StatusCode}.");
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            foreach (var row in CustomerMapper.Map(document.RootElement))
            {
                if (seenCustomerIds.Add(row.CustomerId))
                {
                    allRows.Add(row);
                }
            }

            var nextCursor = ReadNextCursor(document.RootElement);
            if (string.IsNullOrEmpty(nextCursor) || !seenCursors.Add(nextCursor))
            {
                break;
            }

            cursor = nextCursor;
        }

        return (allRows, true);
    }

    private static string? ReadNextCursor(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Object &&
            root.TryGetProperty("next_cursor", out var cursorProp) &&
            cursorProp.ValueKind == JsonValueKind.String)
        {
            var value = cursorProp.GetString()?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }

        return null;
    }

    /// <summary>
    /// Explicit synthetic/fictional sample rows for UI layout preview only (Decision 30).
    /// Clearly labeled synthetic; never mixed with real Hub responses.
    /// </summary>
    public static IReadOnlyList<CustomerRow> CreateSyntheticPreviewRows() => new[]
    {
        new CustomerRow(
            "synthetic-walk-in",
            "مشتری عمومی بی‌نام (نمونه ساختگی)",
            "—",
            4_850_000,
            0,
            new[]
            {
                new CustomerInvoiceSummary("فاکتور ۱۰۴ (ساختگی)", 2_350_000, "ISSUED"),
                new CustomerInvoiceSummary("فاکتور ۱۰۱ (ساختگی)", 2_500_000, "ISSUED")
            },
            IsSyntheticDemo: true),
        new CustomerRow(
            "synthetic-cust-1",
            "مریم رضایی (نمونه ساختگی)",
            "0912***0101",
            3_200_000,
            450_000,
            new[]
            {
                new CustomerInvoiceSummary("فاکتور ۱۰۵ (ساختگی)", 1_750_000, "ISSUED"),
                new CustomerInvoiceSummary("فاکتور ۹۸ (ساختگی)", 1_450_000, "ISSUED")
            },
            IsSyntheticDemo: true,
            OldestUnpaidDate: "1405/08/19 (ساختگی)"),
        new CustomerRow(
            "synthetic-cust-2",
            "علی محمدی (نمونه ساختگی)",
            "0912***0102",
            1_120_000,
            0,
            new[]
            {
                new CustomerInvoiceSummary("فاکتور ۱۰۲ (ساختگی)", 1_120_000, "ISSUED")
            },
            IsSyntheticDemo: true)
    };
}

public static class CustomerDirectoryFilter
{
    public static IReadOnlyList<CustomerRow> Apply(
        IReadOnlyList<CustomerRow> customers,
        string? searchQuery)
    {
        ArgumentNullException.ThrowIfNull(customers);
        var normalized = NormalizeTextSearchKey(searchQuery);
        if (string.IsNullOrEmpty(normalized))
        {
            return customers;
        }

        var phoneKey = NormalizePhoneSearchKey(searchQuery);
        return customers
            .Where(row =>
                NormalizeTextSearchKey(row.Name).Contains(normalized, StringComparison.Ordinal) ||
                NormalizeTextSearchKey(row.Phone).Contains(normalized, StringComparison.Ordinal) ||
                (!string.IsNullOrEmpty(phoneKey) &&
                 NormalizePhoneSearchKey(row.Phone).Contains(phoneKey, StringComparison.Ordinal)))
            .ToArray();
    }

    internal static string NormalizeTextSearchKey(string? value)
    {
        var raw = HubConnectionResolver.NormalizeSearchDigits(value);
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

    internal static string NormalizePhoneSearchKey(string? value)
    {
        var raw = HubConnectionResolver.NormalizeSearchDigits(value);
        if (string.IsNullOrEmpty(raw))
        {
            return string.Empty;
        }

        var digits = new StringBuilder(raw.Length);
        foreach (var ch in raw)
        {
            if (ch is >= '0' and <= '9')
            {
                digits.Append(ch);
            }
            else if (ch is '+' or ' ' or '-' or '–' or '(' or ')' or '\u00A0' or '\u2009' or '\u200C' or '\u200E' or '\u200F')
            {
                continue;
            }
            else
            {
                // Contains non-phone letters/symbols; do not treat as a pure phone query.
                return string.Empty;
            }
        }

        var s = digits.ToString();
        if (s.StartsWith("0098", StringComparison.Ordinal) && s.Length > 4)
        {
            s = s[4..];
        }
        else if (s.StartsWith("989", StringComparison.Ordinal))
        {
            s = s[2..];
        }
        else if (s.StartsWith("09", StringComparison.Ordinal))
        {
            s = s[1..];
        }

        return s;
    }
}

public static class CustomerMapper
{
    public static IReadOnlyList<CustomerRow> Map(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException("Hub customer response must contain an items array.");
        }

        var rows = new List<CustomerRow>();
        foreach (var item in items.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
                continue;

            var customerId = RequiredString(item, "customer_id");
            var name = OptionalString(item, "name") ?? "مشتری عمومی";
            var phone = OptionalString(item, "phone") ?? "—";
            var totalPurchases = OptionalInt64(item, "total_purchases_rials") ?? 0;
            var outstanding = OptionalInt64(item, "outstanding_rials")
                ?? OptionalInt64(item, "receivable_rials")
                ?? 0;
            var oldestUnpaid = OptionalString(item, "oldest_unpaid_date")
                ?? OptionalString(item, "oldest_unpaid_invoice_date");
            var recent = ReadRecentInvoices(item);

            rows.Add(new CustomerRow(
                customerId,
                name,
                phone,
                totalPurchases,
                outstanding,
                recent,
                OldestUnpaidDate: oldestUnpaid));
        }

        return rows;
    }

    public static IReadOnlyList<CustomerRow> AggregateFromInvoices(JsonElement root) =>
        AggregateFromInvoicePages(new[] { root });

    public static IReadOnlyList<CustomerRow> AggregateFromInvoicePages(IEnumerable<JsonElement> pageRoots)
    {
        ArgumentNullException.ThrowIfNull(pageRoots);

        var groups = new Dictionary<string, CustomerAccumulator>(StringComparer.OrdinalIgnoreCase);
        var seenInvoiceIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var root in pageRoots)
        {
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
            {
                throw new JsonException("Hub invoices response must contain an items array.");
            }

            foreach (var item in items.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object)
                    continue;

                var invoiceId = OptionalString(item, "invoice_id");
                if (!string.IsNullOrEmpty(invoiceId) && !seenInvoiceIds.Add(invoiceId))
                    continue;

                var status = (OptionalString(item, "status") ?? "ISSUED").ToUpperInvariant();
                if (status is "CANCELLED" or "CANCELED" or "REVOKED" or "SUPERSEDED" or "DRAFT")
                    continue;

                var (customerKey, customerName, customerPhone) = ExtractCustomerIdentity(item);
                var amount = OptionalInt64(item, "amount_rials")
                    ?? OptionalInt64(item, "total_rials")
                    ?? OptionalInt64(item, "payable_rials")
                    ?? 0;
                var remaining = OptionalInt64(item, "remaining_balance_rials")
                    ?? OptionalInt64(item, "remaining_balance")
                    ?? 0;
                var number = FormatInvoiceNumber(item);

                if (!groups.TryGetValue(customerKey, out var acc))
                {
                    acc = new CustomerAccumulator(customerKey, customerName, customerPhone);
                    groups[customerKey] = acc;
                }
                else
                {
                    if ((acc.Name == "مشتری عمومی بی‌نام" || acc.Name.StartsWith("مشتری (", StringComparison.Ordinal)) &&
                        customerName != "مشتری عمومی بی‌نام" &&
                        !customerName.StartsWith("مشتری (", StringComparison.Ordinal))
                    {
                        acc.Name = customerName;
                    }

                    if (acc.Phone.Contains('*', StringComparison.Ordinal) &&
                        !customerPhone.Contains('*', StringComparison.Ordinal) &&
                        customerPhone != "—")
                    {
                        acc.Phone = customerPhone;
                    }
                }

                acc.TotalPurchasesRials = SaturatingAdd(acc.TotalPurchasesRials, Math.Max(0, amount));
                acc.OutstandingRials = SaturatingAdd(acc.OutstandingRials, Math.Max(0, remaining));
                if (remaining > 0)
                {
                    var unpaidDate = ExtractInvoiceDateDisplay(item, out var unpaidUtc);
                    if (unpaidUtc is DateTimeOffset dto)
                    {
                        if (acc.OldestUnpaidUtc is null || dto < acc.OldestUnpaidUtc.Value)
                        {
                            acc.OldestUnpaidUtc = dto;
                            acc.OldestUnpaidDisplay = unpaidDate;
                        }
                    }
                    else if (acc.OldestUnpaidDisplay is null && unpaidDate is not null)
                    {
                        acc.OldestUnpaidDisplay = unpaidDate;
                    }
                }

                if (acc.RecentInvoices.Count < 5)
                {
                    acc.RecentInvoices.Add(new CustomerInvoiceSummary(number, Math.Max(0, amount), status));
                }
            }
        }

        return groups.Values
            .OrderByDescending(acc => acc.TotalPurchasesRials)
            .Select(acc => new CustomerRow(
                acc.Key,
                acc.Name,
                acc.Phone,
                acc.TotalPurchasesRials,
                acc.OutstandingRials,
                acc.RecentInvoices.ToArray(),
                OldestUnpaidDate: acc.OldestUnpaidDisplay))
            .ToArray();
    }

    private static long SaturatingAdd(long left, long right)
    {
        if (right > 0 && left > long.MaxValue - right)
        {
            return long.MaxValue;
        }

        return left + right;
    }

    private static (string Key, string Name, string Phone) ExtractCustomerIdentity(JsonElement item)
    {
        string? name = OptionalString(item, "customer_name");
        string? phone = OptionalString(item, "customer_phone") ?? OptionalString(item, "masked_mobile");

        if (item.TryGetProperty("customer", out var customer))
        {
            if (customer.ValueKind == JsonValueKind.Object)
            {
                name ??= OptionalString(customer, "name");
                phone ??= OptionalString(customer, "masked_mobile")
                    ?? OptionalString(customer, "phone");
            }
            else if (customer.ValueKind == JsonValueKind.String)
            {
                phone ??= customer.GetString();
            }
        }

        if (string.IsNullOrWhiteSpace(phone) && string.IsNullOrWhiteSpace(name))
        {
            return ("walk-in", "مشتری عمومی بی‌نام", "—");
        }

        var resolvedPhone = string.IsNullOrWhiteSpace(phone) ? "—" : phone.Trim();
        var resolvedName = string.IsNullOrWhiteSpace(name)
            ? (resolvedPhone == "—" ? "مشتری عمومی بی‌نام" : $"مشتری ({resolvedPhone})")
            : name.Trim();

        string key;
        if (resolvedPhone != "—")
        {
            var canonicalPhone = CustomerDirectoryFilter.NormalizePhoneSearchKey(resolvedPhone);
            var normalizedFallback = HubConnectionResolver.NormalizeSearchDigits(resolvedPhone);
            key = !string.IsNullOrEmpty(canonicalPhone)
                ? $"phone:{canonicalPhone}"
                : $"phone:{normalizedFallback}";
        }
        else
        {
            key = $"name:{CustomerDirectoryFilter.NormalizeTextSearchKey(resolvedName)}";
        }

        return (key, resolvedName, resolvedPhone);
    }

    private static string FormatInvoiceNumber(JsonElement item)
    {
        if (OptionalInt64(item, "display_number") is long displayNumber)
        {
            return FormattableString.Invariant($"فاکتور {displayNumber}");
        }

        if (OptionalInt64(item, "number") is long number)
        {
            return FormattableString.Invariant($"فاکتور {number}");
        }

        var textNumber = OptionalString(item, "number")
            ?? OptionalString(item, "invoice_number")
            ?? OptionalString(item, "invoice_id")
            ?? "—";
        return textNumber.StartsWith("فاکتور", StringComparison.Ordinal)
            ? textNumber
            : $"فاکتور {textNumber}";
    }

    private static IReadOnlyList<CustomerInvoiceSummary> ReadRecentInvoices(JsonElement item)
    {
        if (!item.TryGetProperty("recent_invoices", out var invoices) ||
            invoices.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<CustomerInvoiceSummary>();
        }

        var list = new List<CustomerInvoiceSummary>();
        foreach (var entry in invoices.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object)
                continue;
            var number = FormatInvoiceNumber(entry);
            var amount = OptionalInt64(entry, "amount_rials")
                ?? OptionalInt64(entry, "total_rials")
                ?? 0;
            list.Add(new CustomerInvoiceSummary(number, amount, OptionalString(entry, "status")));
        }

        return list;
    }

    private static string RequiredString(JsonElement parent, string name)
    {
        var value = OptionalString(parent, name);
        return value ?? throw new JsonException($"Customer field {name} must be a non-empty string.");
    }

    private static string? OptionalString(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
            return null;
        if (value.ValueKind != JsonValueKind.String)
            return null;
        var text = value.GetString();
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    private static long? OptionalInt64(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
            return null;
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt64(out var result))
            return null;
        return result;
    }

    private static string? ExtractInvoiceDateDisplay(JsonElement item, out DateTimeOffset? parsedUtc)
    {
        parsedUtc = null;
        var jalali = OptionalString(item, "issued_at_jalali") ?? OptionalString(item, "jalali_date");
        var iso = OptionalString(item, "issued_at_utc")
            ?? OptionalString(item, "issued_at")
            ?? OptionalString(item, "created_at");
        if (iso is not null &&
            DateTimeOffset.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dto))
        {
            parsedUtc = dto;
            if (!string.IsNullOrWhiteSpace(jalali))
            {
                return jalali;
            }

            return JalaliDateConverter.Format(dto);
        }

        return jalali;
    }

    private sealed class CustomerAccumulator(string key, string name, string phone)
    {
        public string Key { get; } = key;
        public string Name { get; set; } = name;
        public string Phone { get; set; } = phone;
        public long TotalPurchasesRials { get; set; }
        public long OutstandingRials { get; set; }
        public DateTimeOffset? OldestUnpaidUtc { get; set; }
        public string? OldestUnpaidDisplay { get; set; }
        public List<CustomerInvoiceSummary> RecentInvoices { get; } = new();
    }
}
