using System.Text.Json;

namespace Kandoo.App;

/// <summary>Capture-mode screen keys for the customer screens (dispatch 2026-12-01, C-AND-CUST).</summary>
public enum CustomerCaptureScreen
{
    Invoices,
    Detail
}

/// <summary>Capture-mode theme keys (plain enum so the net8.0 app-tests can pin the plan).</summary>
public enum CustomerCaptureTheme
{
    Light,
    Dark
}

/// <summary>
/// Pure plan/state/fixtures for the real-screenshot capture mode of the customer invoice
/// screens (C-AND-CUST, dispatch 2026-12-01: "Capture real app light/dark screenshots and
/// attach artifacts; synthetic compositions do not count as app screenshots").
///
/// The populated rows used during capture are explicit synthetic fixtures in the Decision 30
/// pattern ("UI layout preview only") and are labelled as such in the manifest and in this
/// code. The MAUI-side tour driver lives in CustomerScreenCaptureContext (app root); this
/// class is plain data/logic so the app-tests project (net8.0, no MAUI) can gate it.
/// </summary>
public static class CustomerScreenCaptureTour
{
    public const string DefaultOutputDirectory = "artifacts/screens/customer";
    public const string ManifestFileName = "customer-screens-manifest.json";

    /// <summary>One step per (screen, theme). Light first so the board comparison starts there.</summary>
    public static readonly (CustomerCaptureScreen Screen, CustomerCaptureTheme Theme)[] Plan =
    {
        (CustomerCaptureScreen.Invoices, CustomerCaptureTheme.Light),
        (CustomerCaptureScreen.Invoices, CustomerCaptureTheme.Dark),
        (CustomerCaptureScreen.Detail, CustomerCaptureTheme.Light),
        (CustomerCaptureScreen.Detail, CustomerCaptureTheme.Dark),
    };

    internal static int _step;

    public static bool IsActive { get; internal set; }
    public static bool IsFinished { get; internal set; }
    public static string OutputDirectory { get; internal set; } = DefaultOutputDirectory;

    /// <summary>Turns capture mode on. Called once from Program.Main before any UI exists.</summary>
    public static void Activate(string? outputDirectory)
    {
        IsActive = true;
        _step = 0;
        IsFinished = false;
        StepOutcomes.Clear();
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
        StepOutcomes.Clear();
    }

    public static string FileNameFor(CustomerCaptureScreen screen, CustomerCaptureTheme theme) =>
        $"customer-{(screen == CustomerCaptureScreen.Invoices ? "invoices" : "invoice-detail")}-{(theme == CustomerCaptureTheme.Dark ? "dark" : "light")}.png";

    /// <summary>Per-step capture outcomes for the manifest.</summary>
    internal static List<((CustomerCaptureScreen Screen, CustomerCaptureTheme Theme) Step, bool Captured)> StepOutcomes { get; } = new();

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

    /// <summary>Writes the honesty-labelled manifest next to the captured frames.</summary>
    internal static void WriteManifest()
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
                    captured = (bool?)o.Captured,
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
        Directory.CreateDirectory(OutputDirectory);
        File.WriteAllText(
            Path.Combine(OutputDirectory, ManifestFileName),
            JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
    }
}
