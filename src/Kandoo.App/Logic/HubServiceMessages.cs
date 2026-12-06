namespace Kandoo.App.Logic;

/// <summary>
/// The ONE user-facing wording for "the Kandoo service is not reachable", shared by every screen
/// so a store owner never sees a different story per page.
/// </summary>
/// <remarks>
/// M-025 item 4 is a store-facing constraint, not a style preference:
/// - the screen may say only <see cref="UnavailableTitle"/> plus a retry button;
/// - the words "Hub"/"هاب", a raw English exception message and a port number must NOT appear on
///   screen. The owner cannot act on "actively refused it (localhost:49545)"; it reads as a crash
///   and it leaks implementation detail into a Persian retail UI;
/// - the technical text (exception, endpoint, log path) stays behind "copy error report".
///
/// Everything here is plain data so it compiles into the net8.0 test project and can be asserted
/// directly. <c>HubServiceMessagesTests</c> pins the constraints above: no Latin letters, no
/// digits, no "هاب"/"Hub".
/// </remarks>
public static class HubServiceMessages
{
    /// <summary>The only sentence the screen shows when the service is unreachable.</summary>
    public const string UnavailableTitle = "سرویس کندو در دسترس نیست";

    /// <summary>Explains the situation without blaming the owner or naming internals.</summary>
    public const string UnavailableSubtitle =
        "ارتباط با سرویس کندو برقرار نشد. چند لحظه صبر کنید و دوباره تلاش کنید.";

    /// <summary>Primary action on the error card.</summary>
    public const string RetryLabel = "تلاش دوباره";

    /// <summary>
    /// Secondary action. The technical detail lives here, never on the card itself.
    /// </summary>
    public const string CopyReportLabel = "کپی گزارش خطا";

    /// <summary>Shown after the report is on the clipboard; no exception text is appended.</summary>
    public const string CopyReportSucceeded = "گزارش کپی شد";

    /// <summary>Shown when the clipboard itself fails; still no exception text.</summary>
    public const string CopyReportFailed = "کپی گزارش انجام نشد";

    /// <summary>
    /// Shown when the app could not start the service at all. Deliberately the same sentence as
    /// <see cref="UnavailableTitle"/>: the owner's action is identical (retry), and M-025 forbids
    /// telling them which of the two happened.
    /// </summary>
    public const string CouldNotStartService = UnavailableTitle;

    /// <summary>Generic, non-technical title for a failure that is not a service outage.</summary>
    public const string UnexpectedTitle = "خطای غیرمنتظره";

    /// <summary>Subtitle for <see cref="UnexpectedTitle"/>: no exception text on screen.</summary>
    public const string UnexpectedSubtitle =
        "انجام این کار با خطا مواجه شد. گزارش خطا را کپی کنید یا دوباره تلاش کنید.";

    /// <summary>
    /// Label for the log folder inside the copied report. Technical by design: the report is the
    /// support channel (M-025 item 5 requires the log path to be named there).
    /// </summary>
    public const string LogsPathLabel = "LogsDirectory";

    /// <summary>Title for the copyable report itself (technical, support-facing).</summary>
    public const string ReportHeader = "Kandoo diagnostic report";
}
