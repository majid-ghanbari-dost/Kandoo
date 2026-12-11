namespace Kandoo.App;

/// <summary>Per-invoice customer-number decision; never a store-wide preference.</summary>
public static class InvoiceCustomerNumber
{
    public static bool TryCreate(bool numberEnabled, string? phone, out string? normalizedPhone,
        out bool declined)
    {
        declined = !numberEnabled;
        normalizedPhone = numberEnabled ? phone?.Trim() : null;
        if (!numberEnabled) return true;
        if (string.IsNullOrWhiteSpace(normalizedPhone))
        {
            normalizedPhone = null;
            return false;
        }
        return true;
    }
}
