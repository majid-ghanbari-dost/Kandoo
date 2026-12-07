using Microsoft.Maui.Storage;

namespace Kandoo.App;

/// <summary>
/// Local, honest signal for "has this store ever issued an invoice?" — used only to pick the
/// right empty state on the store workspace (PO 2026-12-01 Stage-2 §5.2: state A = no invoice
/// yet vs state C = queue empty but invoices were received/issued before). The Hub has no
/// invoice-list endpoint (C-91), so this flag is written by the create flow on success and
/// complemented, in demo installs, by the local SMS outbox log.
/// </summary>
internal static class LocalInvoiceHistory
{
    public const string PreferenceKey = "kandoo.invoice.everIssued";

    public static void MarkIssued()
    {
        try
        {
            Preferences.Default.Set(PreferenceKey, true);
        }
        catch
        {
            // Best effort; worst case the workspace shows the "first invoice" empty state.
        }
    }

    public static bool HasHistory()
    {
        try
        {
            if (Preferences.Default.Get(PreferenceKey, false))
            {
                return true;
            }
        }
        catch
        {
            // fall through to the outbox probe
        }

        return HasDemoOutboxEvidence();
    }

    private static bool HasDemoOutboxEvidence()
    {
        try
        {
            var outboxFile = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "outbox",
                "demo-sms.log");
            return File.Exists(outboxFile) && new FileInfo(outboxFile).Length > 0;
        }
        catch
        {
            return false;
        }
    }
}
