namespace Kandoo.App.Logic;

/// <summary>
/// The page→type table used by the CI screenshot harness to open ONE named screen on demand.
/// </summary>
/// <remarks>
/// M-027 §1 asks the screenshot job for the product form, the invoice screen with data, the list pages,
/// full-height captures and the error states. Until now the capture script could not reach any of them:
/// <c>Capture-AppScreens.ps1</c> launches the app and saves the launch frame, and the honest fallback
/// was to delete every frame identical to the previous one ("no navigation hook"). This type closes
/// that gap by making the screen name a first-class value instead of something a script guesses.
///
/// Deliberately UI-free (no MAUI types): it compiles into the net8.0 test project, so the names, the
/// start-screen pinning and the "unknown name refuses instead of silently capturing the wrong screen"
/// rule are all pinned by tests rather than by CI logs.
/// </remarks>
public static class ScreenAuditPlan
{
    /// <summary>
    /// Environment variable that pins the harness to one screen. Read only when the app is a
    /// screenshot harness (<see cref="IsCaptureRequested"/>); a store build never sees it.
    /// </summary>
    public const string ScreenVariable = "KANDOO_SCREEN";

    /// <summary>Environment variable that chooses the theme for the capture run.</summary>
    public const string ThemeVariable = "KANDOO_THEME";

    /// <summary>
    /// Screen names the harness accepts, mapped to the file name the evidence INDEX uses. The names are
    /// the ones <c>docs/evidence/&lt;sha&gt;/</c> already uses, so a capture does not invent a second
    /// vocabulary for the same screen.
    /// </summary>
    /// <remarks>
    /// The page names are STRINGS, not <c>nameof</c>: this file compiles into the net8.0 test project,
    /// which does not reference MAUI, so naming the page types here would break that project. The
    /// launcher (compiled only into the app) is what actually constructs them, and its switch is pinned
    /// to this list by <c>ScreenAuditPlanTests</c>.
    /// </remarks>
    private static readonly Dictionary<string, string> Pages = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Main"] = "MainPage",
        ["Products"] = "ProductsPage",
        ["Product"] = "ProductEditorPage",
        ["Customers"] = "CustomersPage",
        ["Invoices"] = "InvoicesListPage",
        ["Invoice"] = "CreateInvoicePage",
        ["Review"] = "ReviewQueuePage",
        ["Devices"] = "DevicesPage",
        ["Settings"] = "SettingsPage",
        ["Accounting"] = "AccountingPage",
        ["Receivables"] = "ReceivablesPage",
        ["States"] = "StatesPage",
        ["Returns"] = "ReturnsPage",
    };

    /// <summary>Every screen the audit pack can open, in a stable order.</summary>
    public static IReadOnlyList<string> ScreenNames { get; } =
        new[] { "Main", "Products", "Product", "Customers", "Invoices", "Invoice", "Review", "Devices", "Settings", "Accounting", "Receivables", "States", "Returns" };

    /// <summary>
    /// KANDOO_SCROLL=end asks the open page to scroll to its end before the frame is taken (M-027 §1:
    /// "every page scrolled to its end, not only the top"). A separate switch, because it is a second
    /// state of the SAME page, not another screen.
    /// </summary>
    public const string ScrollVariable = "KANDOO_SCROLL";

    /// <summary>True when the harness asked for the end-of-page state.</summary>
    public static bool IsEndScrollRequested(string? value = null) =>
        string.Equals((value ?? Environment.GetEnvironmentVariable(ScrollVariable))?.Trim(), "end",
            StringComparison.OrdinalIgnoreCase);

    /// <summary>True when this process was started by the screenshot harness to open one screen.</summary>
    public static bool IsCaptureRequested(string? value = null) =>
        !string.IsNullOrWhiteSpace(value ?? Environment.GetEnvironmentVariable(ScreenVariable));

    /// <summary>
    /// Normalises a requested screen name to its canonical spelling. Returns null for an unknown or
    /// missing name so the caller can refuse instead of capturing the wrong screen under the right file
    /// name (the exact failure the old script had).
    /// </summary>
    public static string? ResolveScreenName(string? requested)
    {
        if (string.IsNullOrWhiteSpace(requested))
        {
            return null;
        }

        var trimmed = requested.Trim();
        return ScreenNames.FirstOrDefault(name => string.Equals(name, trimmed, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The page type name for a requested screen, or null when the name is not in the plan.</summary>
    public static string? PageTypeFor(string? requested)
    {
        var canonical = ResolveScreenName(requested);
        return canonical is null ? null : Pages[canonical];
    }

    /// <summary>The evidence file name for a screen/theme pair (matches docs/evidence naming).</summary>
    public static string EvidenceFileName(string screen, string theme) =>
        FormattableString.Invariant($"{ResolveScreenName(screen) ?? screen}-{theme.Trim().ToLowerInvariant()}.png");

    /// <summary>
    /// The evidence file name for the END-of-page state of a screen/theme pair (M-027 §1). A separate
    /// name, because it is a second frame of the same page: two files with one name would silently
    /// overwrite each other and the INDEX would cite a frame that no longer exists.
    /// </summary>
    public static string EndStateEvidenceFileName(string screen, string theme) =>
        FormattableString.Invariant($"{ResolveScreenName(screen) ?? screen}-end-{theme.Trim().ToLowerInvariant()}.png");

    /// <summary>
    /// Screens whose data set must be loaded before capture. The audit pack is about populated screens,
    /// so the harness reports these separately from the empty-state captures.
    /// </summary>
    public static IReadOnlyList<string> RequiresData { get; } =
        new[] { "Products", "Customers", "Invoices", "Review", "Devices", "Accounting", "Receivables" };
}

/// <summary>
/// The decision table for the visual checks M-027 §2 makes a build requirement.
/// </summary>
/// <remarks>
/// Keeping the thresholds here (not inside the PowerShell) means the rule is unit-tested and the script
/// only reports pixels. The three rules in §2 are: contrast below 4.5:1, text cut off / overflowing, and
/// any raw exception text, English technical text, port number or token on a store-facing screen.
/// </remarks>
public static class VisualCheckRules
{
    /// <summary>WCAG AA for normal text; the owner's DEF-04/DEF-10 standard.</summary>
    public const double MinimumContrastRatio = 4.5;

    /// <summary>Pixels of slack before an element counts as cut off at the window edge.</summary>
    public const int ClippingTolerancePixels = 2;

    private static readonly System.Text.RegularExpressions.Regex PortPattern = new(
        @"(localhost|127\.0\.0\.1|0\.0\.0\.0)\s*:\s*\d{2,5}",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);

    private static readonly System.Text.RegularExpressions.Regex ExceptionPattern = new(
        @"\b(System\.)?[A-Za-z]+Exception\b|\bat [A-Za-z0-9_.]+\(|HTTP \d{3}|Bearer\s+[A-Za-z0-9]",
        System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>True when the sampled text/background pair fails WCAG AA.</summary>
    public static bool FailsContrast(double contrastRatio) => contrastRatio < MinimumContrastRatio || double.IsNaN(contrastRatio);

    /// <summary>
    /// WCAG relative luminance of an sRGB triple (0–255). The harness reports the numbers so the INDEX can
    /// state the measured ratio per screen instead of a pass/fail with no evidence.
    /// </summary>
    public static double RelativeLuminance(int red, int green, int blue) =>
        0.2126 * Linearise(red) + 0.7152 * Linearise(green) + 0.0722 * Linearise(blue);

    /// <summary>WCAG contrast ratio between two sRGB triples, always >= 1.</summary>
    public static double ContrastRatio(
        int foregroundRed, int foregroundGreen, int foregroundBlue,
        int backgroundRed, int backgroundGreen, int backgroundBlue)
    {
        var lighter = RelativeLuminance(foregroundRed, foregroundGreen, foregroundBlue);
        var darker = RelativeLuminance(backgroundRed, backgroundGreen, backgroundBlue);
        if (lighter < darker)
        {
            (lighter, darker) = (darker, lighter);
        }

        return (lighter + 0.05) / (darker + 0.05);
    }

    private static double Linearise(int channel)
    {
        var value = Math.Clamp(channel, 0, 255) / 255.0;
        return value <= 0.03928 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }

    /// <summary>
    /// True when a dark screen carries a near-white box (or a light screen a near-black one): the "white
    /// card on a dark page" defect DEF-04/DEF-10 reported, measured rather than eyeballed.
    /// </summary>
    /// <summary>
    /// Share of a frame that may be the opposite theme's surface colour before the page counts as
    /// rendered in the wrong theme. Accent buttons and the navigation rail live there by design.
    /// </summary>
    public const double MaximumInvertedFrameShare = 0.25;

    /// <summary>
    /// How much a pixel must differ from its region's background before it counts as glyph text. Above
    /// anti-aliasing noise, below any contrast a reader could use. A region with nothing this far from
    /// its background has no text of its own (a container, a spacer, a row of colour) and is not sampled.
    /// </summary>
    public const double MinimumGlyphLuminanceDistance = 0.05;

    /// <summary>True when a region contains its own glyph text and can therefore be measured.</summary>
    public static bool HasMeasurableText(double farthestLuminanceDistance) =>
        !double.IsNaN(farthestLuminanceDistance) && farthestLuminanceDistance >= MinimumGlyphLuminanceDistance;

    /// <summary>
    /// The share of a text run's pixels that are background before the region is trusted as a text run.
    /// </summary>
    public const double MinimumBackgroundShare = 0.5;

    /// <summary>
    /// True when a whole frame is inverted, as opposed to carrying the product's accents.</summary>
    public static bool FailsInvertedFrameShare(double share) => share > MaximumInvertedFrameShare;

    public static bool IsInvertedBox(int red, int green, int blue, bool darkPage)
    {
        var luminance = RelativeLuminance(red, green, blue);
        return darkPage ? luminance > 0.85 : luminance < 0.02;
    }

    /// <summary>True when an element's bounds cross the capture edge by more than the tolerance.</summary>
    public static bool FailsClipping(double elementWidth, double elementTop, double elementHeight, double imageHeight) =>
        // Only a run that is PARTLY on screen is cut: an element entirely below the frame is further
        // down the page, not clipped. (The first evidence run reported every row under the fold of the
        // product form as clipped, which made a correct page red.)
        elementTop < imageHeight &&
        elementTop + elementHeight > imageHeight + ClippingTolerancePixels;

    /// <summary>
    /// True when the text is technical and must not appear on a store-facing screen: a port number, a raw
    /// exception name, a stack frame, an HTTP status or a bearer token.
    /// </summary>
    public static bool IsTechnicalLeak(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        return PortPattern.IsMatch(text) || ExceptionPattern.IsMatch(text);
    }

    /// <summary>The reason a text sample is rejected, for the INDEX report. Null when it passes.</summary>
    public static string? ExplainLeak(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        if (PortPattern.IsMatch(text))
        {
            return "port number";
        }

        return ExceptionPattern.IsMatch(text) ? "technical/exception text" : null;
    }
}
