namespace Kandoo.Core;

public enum InvoiceStatus
{
    Draft,
    Extracted,
    Validated,
    Issued,
    Revoked,
    Superseded
}

public enum RetirementReason
{
    Cancel,
    Timeout
}

public sealed record InvoiceItem(
    Guid InvoiceItemId,
    Guid StoreId,
    int LineNumber,
    string Description,
    long QuantityMillis,
    long UnitPriceRials,
    long LineTotalRials,
    string? ProductId = null);

public sealed class Invoice
{
    private readonly List<InvoiceItem> _items = new();

    internal Invoice(Guid invoiceId, Guid storeId, string createdOperationId, Guid createdByDeviceId, DateTimeOffset createdAt, string? externalInvoiceNumber, bool customerPhoneDeclined = false)
    {
        if (invoiceId == Guid.Empty || storeId == Guid.Empty || createdByDeviceId == Guid.Empty || string.IsNullOrWhiteSpace(createdOperationId))
        {
            throw new ArgumentException("Invoice identity, store, device, and creation operation are required.");
        }

        InvoiceId = invoiceId;
        StoreId = storeId;
        CreatedOperationId = createdOperationId;
        CreatedByDeviceId = createdByDeviceId;
        CreatedAt = createdAt;
        ExternalInvoiceNumber = externalInvoiceNumber;
        CustomerPhoneDeclined = customerPhoneDeclined;
        Status = InvoiceStatus.Draft;
    }

    public Guid InvoiceId { get; }
    public Guid StoreId { get; }
    public string CreatedOperationId { get; }
    public Guid CreatedByDeviceId { get; }
    public DateTimeOffset CreatedAt { get; }
    public string? ExternalInvoiceNumber { get; }
    public long? DisplayNumber { get; private set; }
    public InvoiceStatus Status { get; private set; }
    public DateTimeOffset? RetiredAt { get; private set; }
    public RetirementReason? RetirementReason { get; private set; }
    public DateTimeOffset? IssuedAt { get; private set; }
    public string? IssuedPayload { get; private set; }
    public string? IssuedContentSha256 { get; private set; }
    public Guid? CustomerId { get; private set; }

    /// <summary>M-021 §2.1: true when the draft was created with the explicit customer_phone_declined flag.</summary>
    public bool CustomerPhoneDeclined { get; private set; }

    /// <summary>Demo SMS outcome of the issue path: WRITTEN, NO_CUSTOMER_PHONE, or WRITE_FAILED.</summary>
    public string? SmsStatus { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }
    public string? RevocationReason { get; private set; }
    public Guid? RevokedByDeviceId { get; private set; }
    public string? RevocationOperationId { get; private set; }

    /// <summary>Records the demo SMS outcome exactly once, at issue time.</summary>
    internal void SetSmsStatus(string status)
    {
        if (Status != InvoiceStatus.Issued)
        {
            throw new InvalidOperationException("The demo SMS outcome is recorded only on an issued invoice.");
        }

        SmsStatus = status;
    }

    public IReadOnlyList<InvoiceItem> Items => _items.ToArray();

    public void AddItem(InvoiceItem item)
    {
        EnsureMutable();
        if (item.StoreId != StoreId || item.InvoiceItemId == Guid.Empty || item.LineNumber <= 0 ||
            string.IsNullOrWhiteSpace(item.Description) || item.QuantityMillis <= 0 ||
            item.UnitPriceRials < 0 || item.LineTotalRials < 0)
        {
            throw new InvalidOperationException("An invoice item must be valid and belong to the invoice store.");
        }

        if (_items.Any(i => i.LineNumber == item.LineNumber || i.InvoiceItemId == item.InvoiceItemId))
        {
            throw new InvalidOperationException("Invoice item IDs and line numbers must be unique.");
        }

        _items.Add(item);
    }

    public void ChangeCustomer(Guid? customerId)
    {
        EnsureMutable();
        CustomerId = customerId;
    }

    public void ChangeDisplayNumber(long displayNumber) =>
        throw new InvalidOperationException("Display numbers are allocated only by the Hub at successful ISSUE.");

    public void MarkValidated()
    {
        EnsureMutable();
        Status = InvoiceStatus.Validated;
    }

    public void ReplaceIssuedPayload(string payload, string digest)
    {
        EnsureMutable();
        throw new InvalidOperationException("An issued payload can only be created during ISSUE.");
    }

    internal void EnsureIssuable()
    {
        if (RetiredAt is not null || Status is InvoiceStatus.Issued or InvoiceStatus.Revoked or InvoiceStatus.Superseded)
        {
            throw new InvalidOperationException("A retired or terminal invoice cannot be issued.");
        }

        if (_items.Count == 0)
        {
            throw new InvalidOperationException("At least one valid item is required before ISSUE.");
        }
    }

    internal void Issue(long displayNumber, DateTimeOffset issuedAt, string payload, string digest)
    {
        EnsureIssuable();
        if (displayNumber <= 0 || string.IsNullOrWhiteSpace(payload) || string.IsNullOrWhiteSpace(digest))
        {
            throw new ArgumentException("A positive number and immutable issued snapshot are required.");
        }

        DisplayNumber = displayNumber;
        IssuedAt = issuedAt;
        IssuedPayload = payload;
        IssuedContentSha256 = digest;
        Status = InvoiceStatus.Issued;
    }

    internal void Retire(DateTimeOffset retiredAt, RetirementReason reason)
    {
        EnsureMutable();
        RetiredAt = retiredAt;
        RetirementReason = reason;
    }

    internal void RestoreForPersistence(
        long? displayNumber,
        InvoiceStatus status,
        DateTimeOffset? retiredAt,
        RetirementReason? retirementReason,
        DateTimeOffset? issuedAt,
        string? issuedPayload,
        string? issuedContentSha256,
        Guid? customerId,
        bool customerPhoneDeclined = false,
        string? smsStatus = null,
        DateTimeOffset? revokedAt = null,
        string? revocationReason = null,
        Guid? revokedByDeviceId = null,
        string? revocationOperationId = null)
    {
        DisplayNumber = displayNumber;
        Status = status;
        RetiredAt = retiredAt;
        RetirementReason = retirementReason;
        IssuedAt = issuedAt;
        IssuedPayload = issuedPayload;
        IssuedContentSha256 = issuedContentSha256;
        CustomerId = customerId;
        CustomerPhoneDeclined = customerPhoneDeclined;
        SmsStatus = smsStatus;
        RevokedAt = revokedAt;
        RevocationReason = revocationReason;
        RevokedByDeviceId = revokedByDeviceId;
        RevocationOperationId = revocationOperationId;
    }

    public void Revoke(string reason, Guid actorDeviceId, string operationId, DateTimeOffset revokedAt)
    {
        if (Status != InvoiceStatus.Issued)
        {
            throw new InvalidOperationException("Only an issued invoice can be revoked.");
        }

        var normalizedReason = reason?.Trim();
        if (string.IsNullOrWhiteSpace(normalizedReason) || normalizedReason.Length > 500 ||
            actorDeviceId == Guid.Empty || string.IsNullOrWhiteSpace(operationId) || operationId.Length > 128)
        {
            throw new ArgumentException("A reason, authenticated actor, and operation ID are required for invoice revocation.");
        }

        RevokedAt = revokedAt;
        RevocationReason = normalizedReason;
        RevokedByDeviceId = actorDeviceId;
        RevocationOperationId = operationId;
        Status = InvoiceStatus.Revoked;
    }

    public void Supersede()
    {
        if (Status != InvoiceStatus.Issued)
        {
            throw new InvalidOperationException("Only an issued invoice can be superseded.");
        }

        Status = InvoiceStatus.Superseded;
    }

    private void EnsureMutable()
    {
        if (Status is InvoiceStatus.Issued or InvoiceStatus.Revoked or InvoiceStatus.Superseded || RetiredAt is not null)
        {
            throw new InvalidOperationException("Issued or retired invoice content is immutable.");
        }
    }
}
