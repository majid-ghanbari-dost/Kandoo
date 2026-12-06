namespace Kandoo.App.Logic;

/// <summary>
/// Turns a Hub group-creation failure into what the store user reads (M-026 §1 with the M-025 item 4
/// rule: no raw English technical text on a store-facing screen).
/// </summary>
/// <remarks>
/// The Hub answers <c>409 DUPLICATE_GROUP_NAME</c> when the same name already exists at the same level
/// after trimming and Arabic/Persian letter-digit normalisation. That is a normal user mistake, so it
/// must read as one sentence with no code and no "copy error report" button. Everything else is a
/// technical failure: the user gets a short Persian sentence and the details stay in the report.
///
/// Pure and internal-free, so the wording is pinned by unit tests instead of by a screenshot.
/// </remarks>
public static class ProductGroupErrorWording
{
    public const string DuplicateName = "گروه یا زیرگروهی با همین نام در همین سطح وجود دارد.";
    public const string EmptyName = "نام گروه نمی‌تواند خالی باشد.";
    public const string Unavailable = "سرویس کندو در دسترس نیست. دوباره تلاش کنید.";
    public const string Unexpected = "ثبت گروه ناموفق بود. دوباره تلاش کنید.";

    /// <summary>
    /// The store-facing text for a failure, plus whether the technical details should be offered behind
    /// the copy-report button. Never returns the raw message.
    /// </summary>
    public static (string Text, bool AllowCopyError) Explain(string? message)
    {
        var text = message ?? string.Empty;
        if (text.Contains("DUPLICATE_GROUP_NAME", StringComparison.Ordinal))
        {
            return (DuplicateName, false);
        }

        if (text.Contains("VALIDATION_ERROR", StringComparison.Ordinal) &&
            (text.Contains("name", StringComparison.OrdinalIgnoreCase) || text.Contains("required", StringComparison.OrdinalIgnoreCase)))
        {
            return (EmptyName, false);
        }

        if (text.Contains("HTTP", StringComparison.Ordinal) ||
            text.Contains("HttpRequestException", StringComparison.Ordinal) ||
            text.Contains("No connection could be made", StringComparison.Ordinal))
        {
            return (Unavailable, true);
        }

        return (Unexpected, true);
    }
}
