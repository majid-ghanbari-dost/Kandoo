namespace Kandoo.App;

/// <summary>
/// M-021 (R-028 §2 row 2, customer side): when the operator switches the customer-number
/// field OFF for an invoice («مشتری شماره نمی‌دهد», stored as customer_phone_declined=true),
/// the invoice gets NO digital invoice and NO SMS and **the customer never sees it in the
/// customer app**. The Hub projection must already exclude such invoices; this guard enforces
/// the ruling at the app boundary as well (defense-in-depth), so a projection leak can never
/// surface one in the customer's feed or detail — evidence, never claims.
/// Pure logic (net8.0, MAUI-free) so the rule is pinned failing-build.
/// </summary>
public static class CustomerVisibilityGuard
{
    /// <summary>A feed row is visible unless it is explicitly flagged as declined.</summary>
    public static bool IsVisible(CustomerListInvoice invoice)
    {
        ArgumentNullException.ThrowIfNull(invoice);
        return invoice.CustomerPhoneDeclined != true;
    }

    /// <summary>A detail is visible unless it is explicitly flagged as declined.</summary>
    public static bool IsVisible(CustomerInvoiceDetail detail)
    {
        ArgumentNullException.ThrowIfNull(detail);
        return detail.CustomerPhoneDeclined != true;
    }
}
