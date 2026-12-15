namespace Kandoo.App;

/// <summary>Capture-mode screen keys for the customer screens (dispatch 2026-12-01, C-AND-CUST; issue #120).</summary>
public enum CustomerCaptureScreen
{
    Invoices,
    Detail,

    /// <summary>Customer-New-Banner state of the invoices screen (new-invoice banner over the list).</summary>
    InvoicesBanner,

    /// <summary>Customer-Empty state of the invoices screen.</summary>
    InvoicesEmpty,

    /// <summary>Customer-Login-v2 (OTP form) as the phone shows it first.</summary>
    Login,

    /// <summary>Customer-Locked state of the login screen.</summary>
    Locked
}

/// <summary>Capture-mode theme keys (plain enum so the net8.0 app-tests can pin the plan).</summary>
public enum CustomerCaptureTheme
{
    Light,
    Dark
}

/// <summary>
/// Pure plan/state/fixtures for the real-screenshot capture of the customer invoice screens
/// (C-AND-CUST, dispatch 2026-12-01: "Capture real app light/dark screenshots and attach
/// artifacts; synthetic compositions do not count as app screenshots").
///
/// The screenshots are taken by <c>scripts/Capture-CustomerScreens.ps1</c> — a Windows UI
/// Automation pipeline in the PR #100 convention (real published exe, real window bounds,
/// UIA-driven navigation). The app's job is only to PLACE the first window on the requested
/// screen with the labelled synthetic fixtures below, driven by the CI-only
/// <c>KANDOO_CAPTURE_SCREENS</c> env var (the same harness pattern as C-DESIGN's
/// <c>KANDOO_FORCE_SETUP</c>). This class is plain data/logic so the net8.0 app-tests can
/// gate the naming plan and the fixtures.
/// </summary>
public static class CustomerScreenCaptureTour
{
    /// <summary>
    /// One evidence file per (screen, theme). The names MUST match what
    /// <c>tools/ci/design-boards/board_manifest.py</c> expects
    /// (screens/&lt;slug&gt;-&lt;theme&gt;.png, slug = XAML name minus "Page.xaml"), so the
    /// captures count as evidence in the M-017 all-screens manifest.
    /// </summary>
    public static readonly (CustomerCaptureScreen Screen, CustomerCaptureTheme Theme)[] Plan =
    {
        (CustomerCaptureScreen.Invoices, CustomerCaptureTheme.Light),
        (CustomerCaptureScreen.Invoices, CustomerCaptureTheme.Dark),
        (CustomerCaptureScreen.Detail, CustomerCaptureTheme.Light),
        (CustomerCaptureScreen.Detail, CustomerCaptureTheme.Dark),
        (CustomerCaptureScreen.InvoicesBanner, CustomerCaptureTheme.Light),
        (CustomerCaptureScreen.InvoicesBanner, CustomerCaptureTheme.Dark),
        (CustomerCaptureScreen.InvoicesEmpty, CustomerCaptureTheme.Light),
        (CustomerCaptureScreen.InvoicesEmpty, CustomerCaptureTheme.Dark),
        (CustomerCaptureScreen.Login, CustomerCaptureTheme.Light),
        (CustomerCaptureScreen.Login, CustomerCaptureTheme.Dark),
        (CustomerCaptureScreen.Locked, CustomerCaptureTheme.Light),
        (CustomerCaptureScreen.Locked, CustomerCaptureTheme.Dark),
    };

    /// <summary>
    /// One evidence file per (screen-state, theme). Invoices/Detail use the canonical
    /// names tools/ci/design-boards/board_manifest.py expects (M-017 all-screens evidence);
    /// the extra states carry explicit suffixes and travel only in the customer artifact.
    /// </summary>
    public static string EvidenceFileName(CustomerCaptureScreen screen, CustomerCaptureTheme theme)
    {
        string slug = screen switch
        {
            CustomerCaptureScreen.Invoices => "CustomerInvoices",
            CustomerCaptureScreen.Detail => "CustomerInvoiceDetail",
            CustomerCaptureScreen.InvoicesBanner => "CustomerInvoices-banner",
            CustomerCaptureScreen.InvoicesEmpty => "CustomerInvoices-empty",
            CustomerCaptureScreen.Login => "CustomerOtp",
            CustomerCaptureScreen.Locked => "CustomerOtp-locked",
            _ => throw new ArgumentOutOfRangeException(nameof(screen))
        };
        return $"{slug}-{(theme == CustomerCaptureTheme.Dark ? "dark" : "light")}.png";
    }

    /// <summary>UIA marker text: the new-invoice banner label (Customer-New-Banner state).</summary>
    public const string BannerMarkerText = "فاکتور جدید";

    /// <summary>UIA marker text: the empty-state line (Customer-Empty).</summary>
    public const string EmptyMarkerText = "هنوز فاکتوری ندارید";

    /// <summary>UIA marker text: the login board title (Customer-Login-v2).</summary>
    public const string LoginMarkerText = "ورود به کندو";

    /// <summary>UIA marker text: the locked-card title (Customer-Locked).</summary>
    public const string LockedMarkerText = "تعداد دفعات دریافت کد تمام شد";

    // ---- capture-mode placement state (set once from Program.Main before any UI) ----

    public static bool IsActive { get; internal set; }
    public static CustomerCaptureScreen Placement { get; internal set; } = CustomerCaptureScreen.Invoices;

    /// <summary>Turns capture mode on with the requested start screen.</summary>
    public static void Activate(CustomerCaptureScreen placement = CustomerCaptureScreen.Invoices)
    {
        IsActive = true;
        Placement = placement;
    }

    /// <summary>Test seam: resets the capture state.</summary>
    public static void ResetForTests()
    {
        IsActive = false;
        Placement = CustomerCaptureScreen.Invoices;
    }

    // ---- honesty labels: the capture script and the tests pin these ----

    public const string ModeLabel =
        "real app window driven by Windows UI Automation (scripts/Capture-CustomerScreens.ps1); "
        + "frames are real renders of the shipped pages, not compositions";

    public const string FixturesLabel =
        "synthetic/fictional rows for UI layout capture only (Decision 30) — not real data";

    public const string ThemeTokensLabel =
        "light = board values verbatim (M-016); dark = UiThemePalette.Dark slots (M-017)";

    // ---- synthetic fixtures (Decision 30 pattern: explicit, fictional, UI-layout-only) ----

    public const string CaptureFixtureStoreId = "capture-store";
    public const string CaptureFixtureStoreName = "فروشگاه نمونهٔ پیش‌نمایش";
    public const string CaptureFixtureInvoiceId = "capture-invoice";
    public const long CaptureFixtureDisplayNumber = 1001;

    /// <summary>UIA marker text: the fixture card title on the invoices list.</summary>
    public const string ListMarkerText = "فاکتور ۱۰۰۱";

    /// <summary>UIA marker text: the items section label, unique to the detail page.</summary>
    public const string DetailMarkerText = "اقلام";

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

    /// <summary>Synthetic/fictional banner state (new-invoice banner over the list) — Decision 30.</summary>
    public static CustomerInvoicesViewState SyntheticBannerState() => new(
        Stores: new[]
        {
            new CustomerStoreSection(CaptureFixtureStoreId, CaptureFixtureStoreName, SyntheticCards()),
        },
        NewInvoiceBanner: SyntheticCards()[0],
        IsEmpty: false);

    /// <summary>Synthetic empty state (Customer-Empty) for UI layout capture only (Decision 30).</summary>
    public static CustomerInvoicesViewState SyntheticEmptyState() => new(
        Stores: Array.Empty<CustomerStoreSection>(),
        NewInvoiceBanner: null,
        IsEmpty: true);

    /// <summary>Synthetic/fictional detail state for UI layout capture only (Decision 30).</summary>
    public static CustomerInvoiceDetailViewState SyntheticDetail() => new(
        HeaderTitle: ListMarkerText,
        StoreName: CaptureFixtureStoreName,
        DateText: "۱۴۰۴/۰۸/۲۴",
        BuyerText: null,
        Items: new[]
        {
            // Row-3 parity (M-028 §3/§5): identity parts + digit tag + barcode as the row
            // shows them when recorded — still a labelled preview sample (Decision 30).
            new CustomerLineItemRow(
                "کالای نمونهٔ پیش‌نمایش × ۲",
                "۱٬۸۰۰٬۰۰۰ تومان",
                new[] { "نوع بادکنک", "رنگ سبز کرومی", "تگ ۱۰۲", "بارکد 626000123456" }),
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
}
