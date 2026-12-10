using Kandoo.Core;

namespace Kandoo.Hub;

/// <summary>
/// C-99: store-level invoice list reads. The M-021 §2.1 audit columns
/// (customer_phone_declined, sms_status) are ensured by <see cref="SqliteHubTransaction"/>;
/// this partial only reads.
/// </summary>
public sealed partial class SqliteHubStore
{
    /// <summary>Every invoice of one store, oldest first. Opens its own short transaction.</summary>
    public IReadOnlyList<Invoice> ListInvoices(Guid storeId)
    {
        if (storeId == Guid.Empty)
        {
            throw new ArgumentException("A store is required.", nameof(storeId));
        }

        lock (_gate)
        {
            ThrowIfDisposed();
            using var transaction = new SqliteHubTransaction(_connection);
            return transaction.GetInvoices().Where(value => value.StoreId == storeId)
                .OrderBy(value => value.CreatedAt).ThenBy(value => value.InvoiceId).ToList();
        }
    }
}
