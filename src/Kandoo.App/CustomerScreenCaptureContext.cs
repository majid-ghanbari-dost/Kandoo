using Microsoft.Maui.Controls;

namespace Kandoo.App;

/// <summary>
/// MAUI-side capture-mode placement for the customer invoice screens (dispatch 2026-12-01,
/// C-AND-CUST; issue #120). Screenshots are taken by the CI script
/// <c>scripts/Capture-CustomerScreens.ps1</c> (the PR #100 UIA convention: real exe, real
/// window bounds). The app's job is only to place the first window on the requested screen
/// with the labelled synthetic fixtures, driven by the CI-only <c>KANDOO_CAPTURE_SCREENS</c>
/// env var — the same harness pattern as C-DESIGN's <c>KANDOO_FORCE_SETUP</c> / M-017's
/// <c>KANDOO_THEME</c>. Role policy is untouched (Windows stays Store-only).
/// Plan/naming/fixtures live in the pure <see cref="CustomerScreenCaptureTour"/>.
/// </summary>
public static class CustomerScreenCaptureContext
{
    // ---- facade onto the pure tour (kept so pages/Program use one name) ----
    public static bool IsActive => CustomerScreenCaptureTour.IsActive;
    public static CustomerCaptureScreen Placement => CustomerScreenCaptureTour.Placement;

    public static void Activate(CustomerCaptureScreen placement = CustomerCaptureScreen.Invoices)
    {
        CustomerScreenCaptureTour.Activate(placement);
        NoteProgress("capture mode activated; placement=" + placement);
        StartWindowHook();
    }

    public static void ResetForTests() => CustomerScreenCaptureTour.ResetForTests();
    public static IReadOnlyList<CustomerInvoiceCard> SyntheticCards() => CustomerScreenCaptureTour.SyntheticCards();
    public static CustomerInvoicesViewState SyntheticInvoicesState() => CustomerScreenCaptureTour.SyntheticInvoicesState();
    public static CustomerInvoicesViewState SyntheticBannerState() => CustomerScreenCaptureTour.SyntheticBannerState();
    public static CustomerInvoicesViewState SyntheticEmptyState() => CustomerScreenCaptureTour.SyntheticEmptyState();
    public static CustomerInvoiceDetailViewState SyntheticDetail() => CustomerScreenCaptureTour.SyntheticDetail();

    /// <summary>Progress file path (read by the capture script; also survives as a diagnostic).</summary>
    public static string ProgressFilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "kandoo.customer-capture-progress.txt");

    /// <summary>Appends a line to the capture progress file (diagnosis when logs are unreachable).</summary>
    public static void NoteProgress(string message)
    {
        try
        {
            File.AppendAllText(
                ProgressFilePath,
                DateTimeOffset.Now.ToString("HH:mm:ss.fff") + " " + message + Environment.NewLine);
        }
        catch { /* evidence tooling must never break the app */ }
    }

    /// <summary>
    /// Waits for the first window and swaps its content to the requested customer screen, so
    /// the capture runs regardless of the local role policy (AppRolePolicy normalizes the role
    /// to Store on Windows; capture mode must not weaken that policy). Capture only — never
    /// active outside KANDOO_CAPTURE_SCREENS.
    /// </summary>
    private static void StartWindowHook()
    {
        _ = Task.Run(async () =>
        {
            for (var attempt = 0; attempt < 600; attempt++)   // up to ~2 minutes
            {
                await Task.Delay(200);
                try
                {
                    var window = Application.Current?.Windows?.FirstOrDefault(w => w.Page is not null);
                    if (window is null)
                        continue;
                    var placement = CustomerScreenCaptureTour.Placement;
                    NoteProgress("window ready; swapping to " + placement);
                    MainThread.BeginInvokeOnMainThread(() =>
                    {
                        // NavigationPage wrapper: the UIA script taps an invoice card on the
                        // list, which pushes the detail page through the real navigation.
                        // Login/Locked place the REAL login page modally over the invoices
                        // home — the same navigation shape the shipped app uses (M-029 §2
                        // evidence for the customer phone screens).
                        if (placement == CustomerCaptureScreen.Detail)
                        {
                            window.Page = new NavigationPage(new CustomerInvoiceDetailPage(
                                CustomerScreenCaptureTour.CaptureFixtureStoreId,
                                CustomerScreenCaptureTour.CaptureFixtureStoreName,
                                CustomerScreenCaptureTour.CaptureFixtureInvoiceId,
                                CustomerScreenCaptureTour.CaptureFixtureDisplayNumber));
                            return;
                        }

                        var home = new NavigationPage(new CustomerInvoicesPage());
                        window.Page = home;
                        if (placement is CustomerCaptureScreen.Login or CustomerCaptureScreen.Locked)
                        {
                            // The login page is placed modally over the home — the same
                            // shape the shipped app uses (PushModalAsync is on INavigation).
                            _ = home.Navigation.PushModalAsync(new CustomerOtpPage());
                        }
                    });
                    return;
                }
                catch (Exception ex)
                {
                    NoteProgress("window hook: " + ex.GetType().Name + " " + ex.Message);
                }
            }

            NoteProgress("window hook timed out");
        });
    }
}
