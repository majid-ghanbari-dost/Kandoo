using Microsoft.Maui.Controls;

namespace Kandoo.App;

/// <summary>
/// MAUI-side driver for the real-screenshot capture mode of the customer invoice screens
/// (dispatch 2026-12-01, C-AND-CUST). The app itself drives this tour (the CI capture script
/// cannot drive the app — its own header says so), so the frames are REAL app renders in both
/// themes. Triggered only by <c>--capture-customer-screens</c> or
/// <c>KANDOO_CAPTURE_SCREENS=1</c> — never implicitly. Plan/state/fixtures live in the pure
/// <see cref="CustomerScreenCaptureTour"/> (net8.0-testable); this class adds the MAUI tour.
/// </summary>
public static class CustomerScreenCaptureContext
{
    // ---- facade onto the pure tour (kept so pages/Program use one name) ----
    public static bool IsActive => CustomerScreenCaptureTour.IsActive;
    public static string OutputDirectory => CustomerScreenCaptureTour.OutputDirectory;
    public static void Activate(string? outputDirectory)
    {
        CustomerScreenCaptureTour.Activate(outputDirectory);
        // Write an initial manifest immediately: if the process dies before the tour ends,
        // the artifact still proves the mode activated (and how far it got).
        try { CustomerScreenCaptureTour.WriteManifest(); }
        catch { /* evidence tooling must never break startup */ }
        NoteProgress("capture mode activated; output=" + CustomerScreenCaptureTour.OutputDirectory);
        StartWindowHook();
    }

    /// <summary>
    /// Waits for the first window and swaps its content to the customer invoice screens, so
    /// the tour runs regardless of the local role policy (AppRolePolicy normalizes the role
    /// to Store on Windows; capture mode must not weaken that policy). Capture only — never
    /// active outside --capture-customer-screens / KANDOO_CAPTURE_SCREENS=1.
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
                    NoteProgress("window ready; swapping to CustomerInvoicesPage");
                    MainThread.BeginInvokeOnMainThread(() =>
                    {
                        // NavigationPage wrapper: the tour pushes/pops the detail page.
                        window.Page = new NavigationPage(new CustomerInvoicesPage());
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

    /// <summary>Appends a line to the capture progress file (diagnosis when logs are unreachable).</summary>
    public static void NoteProgress(string message)
    {
        try
        {
            Directory.CreateDirectory(CustomerScreenCaptureTour.OutputDirectory);
            File.AppendAllText(
                Path.Combine(CustomerScreenCaptureTour.OutputDirectory, "customer-screens-progress.txt"),
                DateTimeOffset.Now.ToString("HH:mm:ss.fff") + " " + message + Environment.NewLine);
        }
        catch { /* evidence tooling must never break the app */ }
    }
    public static void ResetForTests() => CustomerScreenCaptureTour.ResetForTests();
    public static IReadOnlyList<CustomerInvoiceCard> SyntheticCards() => CustomerScreenCaptureTour.SyntheticCards();
    public static CustomerInvoicesViewState SyntheticInvoicesState() => CustomerScreenCaptureTour.SyntheticInvoicesState();
    public static CustomerInvoiceDetailViewState SyntheticDetail() => CustomerScreenCaptureTour.SyntheticDetail();

    private static bool _driving;

    /// <summary>
    /// Drives the tour from a shown page: for the page's own steps (one per theme) it syncs
    /// the app theme, lets the frame settle, captures the REAL window, then navigates to the
    /// next screen. Pages call this from OnAppearing; a driving flag prevents re-entry.
    /// </summary>
    public static async Task OnPageShown(ContentPage page, INavigation navigation, int settleMilliseconds = 1500)
    {
        if (!CustomerScreenCaptureTour.IsActive || CustomerScreenCaptureTour.IsFinished || _driving)
            return;

        var shown = page switch
        {
            CustomerInvoicesPage => CustomerCaptureScreen.Invoices,
            CustomerInvoiceDetailPage => CustomerCaptureScreen.Detail,
            _ => (CustomerCaptureScreen?)null
        };
        if (shown is null)
            return;

        _driving = true;
        NoteProgress("page shown: " + shown);
        try
        {
            while (CustomerScreenCaptureTour._step < CustomerScreenCaptureTour.Plan.Length
                   && CustomerScreenCaptureTour.Plan[CustomerScreenCaptureTour._step].Screen == shown)
            {
                var (screen, theme) = CustomerScreenCaptureTour.Plan[CustomerScreenCaptureTour._step];
                if (Application.Current is { } appTheme)
                    appTheme.UserAppTheme = theme == CustomerCaptureTheme.Dark ? AppTheme.Dark : AppTheme.Light;
                await Task.Delay(settleMilliseconds);

                Directory.CreateDirectory(CustomerScreenCaptureTour.OutputDirectory);
                var path = Path.Combine(CustomerScreenCaptureTour.OutputDirectory,
                    CustomerScreenCaptureTour.FileNameFor(screen, theme));
                CustomerScreenCapture.TryCapture(page, theme, path);
                var wrote = File.Exists(path);
                CustomerScreenCaptureTour.StepOutcomes.Add(
                    (CustomerScreenCaptureTour.Plan[CustomerScreenCaptureTour._step], wrote));
                NoteProgress("step " + screen + "/" + theme + " captured=" + wrote);
                CustomerScreenCaptureTour._step++;
            }

            if (CustomerScreenCaptureTour._step >= CustomerScreenCaptureTour.Plan.Length)
            {
                CustomerScreenCaptureTour.IsFinished = true;
                NoteProgress("tour complete; quitting");
                if (Application.Current is { } appQuit)
                    appQuit.Quit();
                return;
            }

            // The remaining step is on a different screen (the while loop above drains all
            // steps of the current page, light and dark, before we get here).
            var nextScreen = CustomerScreenCaptureTour.Plan[CustomerScreenCaptureTour._step].Screen;
            try
            {
                if (nextScreen == CustomerCaptureScreen.Detail)
                {
                    NoteProgress("navigating to Detail");
                    await navigation.PushAsync(new CustomerInvoiceDetailPage(
                        CustomerScreenCaptureTour.CaptureFixtureStoreId,
                        CustomerScreenCaptureTour.CaptureFixtureStoreName,
                        CustomerScreenCaptureTour.CaptureFixtureInvoiceId,
                        CustomerScreenCaptureTour.CaptureFixtureDisplayNumber));
                    NoteProgress("detail pushed");
                }
                else
                {
                    NoteProgress("navigating back to Invoices");
                    await navigation.PopAsync();
                    NoteProgress("popped");
                }
            }
            catch (Exception navEx)
            {
                NoteProgress("navigation error: " + navEx.GetType().Name + " " + navEx.Message);
            }
        }
        catch (Exception ex)
        {
            // The tour is evidence tooling: never let it break the app.
            NoteProgress("tour error: " + ex);
        }
        finally
        {
            _driving = false;
            try { CustomerScreenCaptureTour.WriteManifest(); }
            catch { /* manifest is best-effort */ }
        }
    }
}

/// <summary>
/// Platform capture of the visible page window. The Windows implementation lives in
/// Platforms/Windows (PrintWindow + WinRT PNG encoder); other platforms compile the call away.
/// </summary>
public static partial class CustomerScreenCapture
{
    static partial void CaptureTo(ContentPage page, bool dark, string path);

    /// <summary>Best-effort capture: a failure must never break the app.</summary>
    public static void TryCapture(ContentPage page, CustomerCaptureTheme theme, string path)
    {
        try
        {
            if (OperatingSystem.IsWindows())
                CaptureTo(page, theme == CustomerCaptureTheme.Dark, path);
        }
        catch
        {
            // Capture is evidence tooling; the manifest gap (captured=false) is the honest report.
        }
    }
}
