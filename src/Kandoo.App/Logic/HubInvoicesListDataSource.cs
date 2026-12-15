using System.Text.Json;

namespace Kandoo.App;

/// <summary>C-99 invoice list projection. Synthetic fixtures must not contain customer data.</summary>
public sealed record InvoiceListRow(string Number, string Status, bool CustomerPhoneDeclined, string? SmsStatus)
{
    public string CustomerMarker => CustomerPhoneDeclined ? "شماره نداده" : "";
    // Never show an SMS status for a numberless invoice, even if a server sends one.
    public string? SmsLabel => CustomerPhoneDeclined ? null : SmsStatus switch
    {
        "WRITTEN" => "پیامک در صندوق خروجی ثبت شد",
        "WRITE_FAILED" => "ارسال پیامک ناموفق بود",
        "NO_CUSTOMER_PHONE" => null,
        _ => null
    };
}

public sealed record InvoiceListPage(IReadOnlyList<InvoiceListRow> Items, string? NextCursor);

public sealed class HubInvoicesListDataSource(HttpClient client, HubConnectionSettings settings)
{
    public async Task<InvoiceListPage> LoadAsync(string? cursor = null, CancellationToken cancellationToken = default)
    {
        var baseUrl = HubApiUtilities.ValidatedBaseUrl(settings);
        var suffix = string.IsNullOrEmpty(cursor) ? "" : "&cursor=" + Uri.EscapeDataString(cursor);
        using var request = new HttpRequestMessage(HttpMethod.Get,
            $"{baseUrl}/v1/stores/{settings.StoreId:D}/invoices?limit=50{suffix}");
        HubApiUtilities.Authorize(request, settings);
        using var response = await client.SendAsync(request, cancellationToken);
        var root = await HubApiUtilities.ReadResponseAsync(response, cancellationToken);
        if (!root.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
            throw new JsonException("Invoice list response is missing items.");
        var rows = new List<InvoiceListRow>();
        foreach (var item in items.EnumerateArray())
        {
            if (!item.TryGetProperty("customer_phone_declined", out var flag) ||
                flag.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                throw new JsonException("Invoice list response is missing the customer-number decision.");
            var declined = flag.GetBoolean();
            var number = item.TryGetProperty("display_number", out var display) && display.ValueKind != JsonValueKind.Null
                ? display.ToString() : "پیش‌نویس";
            var status = HubApiUtilities.RequiredString(item, "status");
            var sms = item.TryGetProperty("sms_status", out var value) && value.ValueKind == JsonValueKind.String
                ? value.GetString() : null;
            rows.Add(new InvoiceListRow(number, status, declined, sms));
        }
        var next = root.TryGetProperty("next_cursor", out var nextValue) && nextValue.ValueKind == JsonValueKind.String
            ? nextValue.GetString() : null;
        return new InvoiceListPage(rows, next);
    }
}
