using Kandoo.Core;

namespace Kandoo.Hub;

/// <summary>Persistence primitives used inside one SQLite transaction.</summary>
public interface IHubTransaction : IDisposable
{
    Product? GetProduct(Guid storeId, string productId);
    IReadOnlyList<Product> GetProducts();
    void SaveProduct(Product product);
    IReadOnlyList<ProductOperatorField> GetProductOperatorFields(Guid storeId, string productId);
    void SaveProductOperatorFields(Guid storeId, string productId, IReadOnlyList<ProductOperatorField> fields);

    /// <summary>Store-scoped group lookup, so an edit can reject an unknown group instead of storing it.</summary>
    ProductGroup? GetProductGroup(Guid storeId, string groupId);

    /// <summary>All groups of a store, roots and subgroups (M-028 §8 management screen).</summary>
    IReadOnlyList<ProductGroup> GetProductGroups(Guid storeId);

    /// <summary>Active products sitting directly in a group — the number a delete confirmation shows.</summary>
    int CountProductsInGroup(Guid storeId, string groupId);

    /// <summary>Renames one group or subgroup; returns <c>RENAMED</c>, <c>UNKNOWN_GROUP</c> or <c>DUPLICATE_GROUP_NAME</c>.</summary>
    string RenameProductGroup(Guid storeId, string groupId, string name);

    /// <summary>
    /// Moves every product of a group to <paramref name="targetGroupId"/> (null = «بدون گروه») and
    /// returns how many moved. Deleting a group clears the subgroup too, per M-028 §8.
    /// </summary>
    int MoveProductsToGroup(Guid storeId, string groupId, string? targetGroupId);

    /// <summary>Deletes the group row itself; the caller moves the products first.</summary>
    bool DeleteProductGroupRow(Guid storeId, string groupId);

    void AppendInventory(InventoryEvent inventoryEvent);
    IReadOnlyList<InventoryEvent> GetInventoryEvents();
    Invoice? GetInvoice(Guid storeId, Guid invoiceId);
    IReadOnlyList<Invoice> GetInvoices();
    void SaveInvoice(Invoice invoice);
    long GetDisplayNumberHighWatermark(Guid storeId);
    void SetDisplayNumberHighWatermark(Guid storeId, long value);
    IReadOnlyList<OperationRecord> GetOperations();
    DraftLock? GetDraftLock(Guid storeId, Guid lockId);
    IReadOnlyList<DraftLock> GetDraftLocks();
    void SaveDraftLock(DraftLock draftLock);
}

/// <summary>
/// Hub aggregate persistence. Execute is the durable idempotency/atomicity
/// boundary; all callback writes and the operation record commit together.
/// </summary>
public interface IHubStore : IDisposable
{
    OperationResult Execute(OperationRequest request, Func<IHubTransaction, string> action);
    OperationResult CreateDraft(
        OperationRequest request,
        Guid invoiceId,
        DateTimeOffset createdAt,
        IEnumerable<InvoiceItem>? items = null,
        string? externalInvoiceNumber = null);
    OperationResult IssueInvoice(OperationRequest request, Guid invoiceId, DateTimeOffset issuedAt);
    void SaveProduct(Product product);
    void AppendInventory(InventoryEvent inventoryEvent);
    void SaveInvoice(Invoice invoice);
    Invoice? GetInvoice(Guid storeId, Guid invoiceId);
    IReadOnlyList<ReplicationLogEntry> ReadReplicationEntries(Guid storeId);
    DateTimeOffset? GetLastSyncAtUtc(Guid storeId);
    long GetDisplayNumberHighWatermark(Guid storeId);
    IReadOnlyList<DraftLock> GetDraftLocks();
    void CompleteTimeout(DraftLock draftLock);
    int GetOutboxDepth(Guid storeId);

    /// <summary>Appends one demo SMS line to the local outbox (C-98, DoD-A point 3).</summary>
    DemoSmsMessage SendDemoSms(Guid storeId, string recipientPhone, string body, long? displayNumber);
    ProductCatalog LoadProductCatalog();
    InventoryLedger LoadInventoryLedger();
    InvoiceService LoadInvoiceService();
    OperationLog LoadOperationLog();
}
