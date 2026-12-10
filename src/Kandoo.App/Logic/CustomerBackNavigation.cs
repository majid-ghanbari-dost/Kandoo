namespace Kandoo.App;

/// <summary>
/// M-031 §2 (PO ruling 2026-12-07) phone-half navigation rules for the customer screens,
/// as pure decisions so the net8.0 app-tests can pin them:
///
/// - Parent-based, not history-based: back on a sub-page returns to the page that opened it
///   (its parent); a sub-page reachable from two places returns to whichever opened it.
/// - Back on Home (the customer root, «فاکتورهای من») leaves the app — the system back
///   gesture and the in-page control do exactly the same thing everywhere.
/// - Unsaved changes: leaving a form with edits asks the ruled question and only then;
///   nothing is asked when nothing changed.
///
/// The customer screens map to the ruling's levels as: Home = CustomerInvoicesPage (root),
/// sub-page = CustomerInvoiceDetailPage, form = CustomerOtpPage (login). The ruled prompt
/// copy lives here verbatim.
/// </summary>
public static class CustomerBackNavigation
{
    /// <summary>Ruled unsaved-changes question (M-031 §2), verbatim.</summary>
    public const string UnsavedQuestion = "تغییرات ذخیره‌نشده دارید";

    /// <summary>Ruled stay choice (M-031 §2), verbatim.</summary>
    public const string UnsavedStayChoice = "ماندن";

    /// <summary>Ruled leave choice (M-031 §2), verbatim.</summary>
    public const string UnsavedLeaveChoice = "خروج بدون ذخیره";

    /// <summary>What a back press does at the customer app's Home (root).</summary>
    public enum HomeBackAction
    {
        /// <summary>Home sits on a modal (opened over the store workspace): close the modal to its parent.</summary>
        CloseToParent,

        /// <summary>Home is the app root: back leaves the app (phone ruling).</summary>
        LeaveApp
    }

    /// <summary>Decides the Home back action from the modal context (M-031 §2 phone).</summary>
    public static HomeBackAction BackOnHome(bool homeIsModal) =>
        homeIsModal ? HomeBackAction.CloseToParent : HomeBackAction.LeaveApp;

    /// <summary>
    /// Leaving a form asks the ruled question only when there are edits. Anything else
    /// (empty form, already-saved form) leaves without any question.
    /// </summary>
    public static bool ShouldPromptUnsaved(bool hasEdits) => hasEdits;

    /// <summary>
    /// Parent-based back target: the page that opened the sub-page. The customer stack is
    /// linear (Home → detail), so the parent is the page below in the navigation stack; a
    /// sub-page opened from two places is pushed from each, so "the page below" is exactly
    /// whichever opened it — never a hard-coded home jump.
    /// </summary>
    public static bool BackGoesToParent(int navigationStackCount) => navigationStackCount > 1;
}
