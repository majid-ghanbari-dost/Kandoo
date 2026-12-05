namespace Kandoo.App;

public enum ReviewDataMode
{
    Fake,
    Real
}

public sealed record ReviewQueueRow(
    string ReviewId,
    string InvoiceNumber,
    string JalaliDate,
    string QueueStatus,
    long AmountRials,
    string? CustomerPhone = null,
    string? Reason = null)
{
    public string AmountDisplay => FormattableString.Invariant($"{AmountRials:N0} ریال");

    // Review.dc.html card cell 1: «مشتری: [شماره‌ی موبایل]» — honest placeholder when the
    // Hub payload carries none (older rows / demo data without a phone).
    public string CustomerPhoneDisplay =>
        string.IsNullOrWhiteSpace(CustomerPhone)
            ? "مشتری: ثبت نشده"
            : $"مشتری: {CustomerPhone}";

    // Review.dc.html card cell 2: «دلیل: [علت اطمینان پایین]» — only for unresolved reviews.
    public string ReasonDisplay =>
        string.IsNullOrWhiteSpace(Reason) ? string.Empty : $"دلیل: {Reason}";
}

public sealed record HubConnectionSettings(string BaseUrl, Guid StoreId, string SessionToken);

public interface IReviewQueueDataSource
{
    Task<IReadOnlyList<ReviewQueueRow>> LoadAsync(CancellationToken cancellationToken);
}
