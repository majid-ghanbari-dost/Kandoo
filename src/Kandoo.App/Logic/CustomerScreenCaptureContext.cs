using System.Text.Json;
using Microsoft.Maui.Controls;

namespace Kandoo.App;

/// <summary>Capture-mode screen keys for the customer screens (dispatch 2026-12-01, C-AND-CUST).</summary>
public enum CustomerCaptureScreen
{
    Invoices,
    Detail
}

/// <summary>
/// Real-screenshot capture mode for the customer invoice screens (C-AND-CUST, dispatch
/// 2026-12-01: "Capture real app light/dark screenshots and attach artifacts; synthetic
/// compositions do not count as app screenshots").
///
/// The app itself drives this tour (the CI capture script cannot drive the app — its own
/// header says so), so the frames are REAL app renders in both themes. The populated rows
/// used during capture are explicit synthetic fixtures in the Decision 30 pattern ("UI layout
/// preview only") and are labelled as such in the manifest and in this code. Triggered only
/// by <c>--capture-customer-screens</c> or <c>KANDOO_CAPTURE_SCREENS=1</c> — never implicitly.
/// </summary>
public static class CustomerScreenCaptureContext
{
    public const string DefaultOutputDirectory = "artifacts/screens/customer";
    public const string ManifestFileName = "customer-screens-manifest.json";

    /// <summary>One step per (screen, theme). Light first so the board comparison starts there.</summary>
    public static readonly (CustomerCaptureScreen Screen, AppTheme Theme)[] Plan =
    {
        (CustomerCaptureScreen.Invoices, AppTheme.Light),
        (CustomerCaptureScreen.Invoices, AppTheme.Dark),
        (CustomerCaptureScreen.Detail, AppTheme.Light),
        (CustomerCaptureScreen.Detail, AppTheme.Dark),
    };

    private static int _step;
    private static bool _driving;

    public static bool IsActive { get; private set; }
    public static bool IsFinished { get; private set; }
    public static string OutputDirectory { get; private set; } = DefaultOutputDirectory;

    /// <summary>Turns capture mode on. Called once from Program.Main before any UI exists.</summary>
    public static void Activate(string? outputDirectory)
    {
        IsActive = true;
        _step = 0;
        IsFinished = false;
        if (!string.IsNullOrWhiteSpace(outputDirectory))
            OutputDirectory = outputDirectory;
    }

    /// <summary>Test seam: resets the tour state.</summary>
    public static void ResetForTests()
    {
        IsActive = false;
        IsFinished = false;
        _step = 0;
        OutputDirectory = DefaultOutputDirectory;
    }

    public static string FileNameFor(CustomerCaptureScreen screen, AppTheme theme) =>
        $"customer-{(screen == CustomerCaptureScreen.Invoices ? "invoices" : "invoice-detail")}-{(theme == AppTheme.Dark ? "dark" : "light")}.png";

    /// <summary>
    /// Drives the tour from a shown page: for the page's own steps (one per theme) it syncs
    /// the app theme, lets the frame settle, captures the REAL window, then navigates to the
    /// next screen. Pages call this from OnAppearing; a driving flag prevents re-entry.
    /// </summary>
    public static async Task OnPageShown(ContentPage page, INavigation navigation, int settleMilliseconds = 1500)
    {
        if (!IsActive || IsFinished || _driving)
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
        try
        {
            while (_step < Plan.Length && Plan[_step].Screen == shown)
            {
                var (screen, theme) = Plan[_step];
                if (Application.Current is { } appTheme)
                    appTheme.UserAppTheme = theme;
                await Task.Delay(settleMilliseconds);

                Directory.CreateDirectory(OutputDirectory);
                var path = Path.Combine(OutputDirectory, FileNameFor(screen, theme));
                CustomerScreenCapture.TryCapture(page, theme, path);
                StepOutcomes.Add((Plan[_step], File.Exists(path)));
                _step++;
            }

            if (_step >= Plan.Length)
            {
                IsFinished = true;
                WriteManifest();
                if (Application.Current is { } appQuit)
                    appQuit.Quit();
                return;
            }

            // The remaining step is on a different screen (the while loop above drains all
            // steps of the current page, light and dark, before we get here).
            var nextScreen = Plan[_step].Screen;
            if (nextScreen == CustomerCaptureScreen.Detail)
            {
                await navigation.PushAsync(new CustomerInvoiceDetailPage(
                    CaptureFixtureStoreId, CaptureFixtureStoreName, CaptureFixtureInvoiceId, CaptureFixtureDisplayNumber));
            }
            else
            {
                await navigation.PopAsync();
            }
        }
        finally
        {
            _driving = false;
        }
    }

    /// <summary>Per-step capture outcomes for the manifest.</summary>
    internal static List<((CustomerCaptureScreen Screen, AppTheme Theme) Step, bool Captured)> StepOutcomes { get; } = new();

    // ---- synthetic fixtures (Decision 30 pattern: explicit, fictional, UI-layout-only) ----

    public const string CaptureFixtureStoreId = "capture-store";
    public const string CaptureFixtureStoreName = "فروشگاه نمونهٔ پیش‌نمایش";
    public const string CaptureFixtureInvoiceId = "capture-invoice";
    public const long CaptureFixtureDisplayNumber = 1001;

    /// <summary>Synthetic/fictional rows for UI layout capture only (Decision 30) — never real data.</summary>
    public static IReadOnlyList<CustomerInvoiceCard> SyntheticCards() => new[]
    {
        new CustomerInvoiceCard(CaptureFixtureStoreId, CaptureFixtureStoreName, "capture-invoice", 1001,
            CustomerBadgeKind.New, CustomerInvoicesViewBuilder.NewBadgeText, "۱۴۰۴/۰۸/۲۴", "۲٬۴۵۰٬۰۰۰ تومان", IsNew: true),
        new CustomerInvoiceCard(CaptureFixtureStoreId, CaptureFixtureStoreName, "capture-invoice-2", 965,
            CustomerBadgeKind.BalanceDue, CustomerInvoicesViewBuilder.BalanceDueBadgeText, "۱۴۰۴/۰۸/۱۹", "۸۹۰٬۰۰۰ تومان", IsNew: false),
    };

    /// <summary>Synthetic/fictional list state for UI layout capture only (Decision 30).</summary>
    public static CustomerInvoicesViewState SyntheticInvoicesState() => new(
        Stores: new[]
        {
            new CustomerStoreSection(CaptureFixtureStoreId, CaptureFixtureStoreName, SyntheticCards()),
        },
        NewInvoiceBanner: null,
        IsEmpty: false);

    /// <summary>Synthetic/fictional detail state for UI layout capture only (Decision 30).</summary>
    public static CustomerInvoiceDetailViewState SyntheticDetail() => new(
        HeaderTitle: "فاکتور ۱۰۰۱",
        StoreName: CaptureFixtureStoreName,
        DateText: "۱۴۰۴/۰۸/۲۴",
        BuyerText: null,
        Items: new[]
        {
            new CustomerLineItemRow("کالای نمونهٔ پیش‌نمایش × ۲", "۱٬۸۰۰٬۰۰۰ تومان"),
            new CustomerLineItemRow("خدمات نمونهٔ پیش‌نمایش", "۶۵۰٬۰۰۰ تومان"),
        },
        PayableText: "۲٬۴۵۰٬۰۰۰ تومان",
        Payments: new[] { new CustomerPaymentRow("نقدی", "۲٬۴۵۰٬۰۰۰ تومان") },
        BalanceText: null,
        DataGaps: new[]
        {
            CustomerInvoiceDetailViewBuilder.GapCustomerName,
            CustomerInvoiceDetailViewBuilder.GapClosing,
        },
        HasDataGaps: true);

    private static void WriteManifest()
    {
        var manifest = new
        {
            mode = "app-self-driven real screenshots (the app navigated itself; frames are real renders, not compositions)",
            fixtures = "synthetic/fictional rows for UI layout capture only (Decision 30) — not real data",
            theme_tokens = "light = board values verbatim (M-016); dark = UiThemePalette.Dark slots (M-017)",
            screens = StepOutcomes.Count > 0
                ? StepOutcomes.Select(o => new
                {
                    screen = o.Step.Screen.ToString(),
                    theme = o.Step.Theme.ToString(),
                    file = FileNameFor(o.Step.Screen, o.Step.Theme),
                    captured = o.Captured,
                }).ToArray()
                : Plan.Select(p => new
                {
                    screen = p.Screen.ToString(),
                    theme = p.Theme.ToString(),
                    file = FileNameFor(p.Screen, p.Theme),
                    captured = (bool?)null,
                }).ToArray(),
            requested = Plan.Length,
        };
        File.WriteAllText(
            Path.Combine(OutputDirectory, ManifestFileName),
            JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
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
    public static void TryCapture(ContentPage page, AppTheme theme, string path)
    {
        try
        {
            if (OperatingSystem.IsWindows())
                CaptureTo(page, theme == AppTheme.Dark, path);
        }
        catch
        {
            // Capture is evidence tooling; the manifest gap (captured=false) is the honest report.
        }
    }
}
