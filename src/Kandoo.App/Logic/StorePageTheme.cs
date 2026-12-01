using System.Globalization;

namespace Kandoo.App;

/// <summary>
/// Framework-free light and dark color ladder for the C-WIN-B Windows screens (Products,
/// ProductEditor, Customers, Returns, Settings, Devices, States, Accounting, Receivables).
/// </summary>
/// <remarks>
/// <para>
/// Light values are the approved board values, verbatim from <c>docs/design/*.dc.html</c>
/// (M-016: the board wins). They are the exact colors the screens shipped with — this type
/// only names them so XAML, code-behind and tests cannot drift apart.
/// </para>
/// <para>
/// The boards define no dark values, so the dark counterparts are the owner-facing dark
/// derivation. Every value that already exists in the C-DESIGN Setup dark ladder
/// (<c>DesignTokens.xaml</c> in PR #100: <c>DarkPage</c>, <c>DarkCard</c>, <c>DarkInput</c>,
/// <c>DarkBorder</c>, <c>DarkText</c>, <c>DarkMuted</c>, <c>DarkMutedDeep</c>,
/// <c>DarkReview</c>, <c>DarkWax</c>) is reused byte-identically so the two screens never
/// disagree in dark mode. The four keys the Setup page never needed
/// (<c>DarkFieldBorder</c>, <c>DarkGreenInline</c>, <c>DarkTableHeader</c>,
/// <c>DarkSelectedRow</c>) are taken from the merged WCAG 2.1 palette
/// (<see cref="UiThemePalette.Dark"/> / PR #111) or derived from it, and each pair that the
/// screens actually paint is asserted at WCAG 2.1 §1.4.3 (4.5:1 body) and §1.4.11 (3:1
/// controls) in <c>CWinBDarkModeThemeTests</c>.
/// </para>
/// </remarks>
public sealed record StoreScreenPalette(
    string PageHex,
    string CardHex,
    string CardHairlineHex,
    string FieldBorderHex,
    string PrimaryTextHex,
    string MutedDeepTextHex,
    string MutedTextHex,
    string WaxSurfaceHex,
    string TableHeaderHex,
    string ReadonlyFieldHex,
    string SelectedRowHex,
    string HoneyHex,
    string OnHoneyTextHex,
    string GreenFillHex,
    string ReviewFillHex,
    string OnFillTextHex,
    string GreenInlineTextHex,
    string ReviewInlineTextHex,
    string MutedFillHex)
{
    /// <summary>Light ladder — the board values the C-WIN-B screens shipped with.</summary>
    public static StoreScreenPalette Light { get; } = new(
        PageHex: "#FFF8E7",
        CardHex: "#FFFFFF",
        CardHairlineHex: "#F0E4C2",
        FieldBorderHex: "#C9B88E",
        PrimaryTextHex: "#2B1D0E",
        MutedDeepTextHex: "#5A4630",
        MutedTextHex: "#6B5A3E",
        WaxSurfaceHex: "#F5E9C8",
        TableHeaderHex: "#FAF2DC",
        ReadonlyFieldHex: "#FAF5E6",
        SelectedRowHex: "#FFF4D6",
        HoneyHex: "#F2A900",
        OnHoneyTextHex: "#2B1D0E",
        GreenFillHex: "#256B43",
        ReviewFillHex: "#9A3B0A",
        OnFillTextHex: "#FFFFFF",
        GreenInlineTextHex: "#256B43",
        ReviewInlineTextHex: "#9A3B0A",
        MutedFillHex: "#5A4630");

    /// <summary>Dark ladder — espresso/cream counterpart of <see cref="Light"/>.</summary>
    public static StoreScreenPalette Dark { get; } = new(
        PageHex: "#1F1710",
        CardHex: "#2A221C",
        CardHairlineHex: "#4A3E31",
        FieldBorderHex: "#8F7653",
        PrimaryTextHex: "#F4EBDD",
        MutedDeepTextHex: "#CDBC9F",
        MutedTextHex: "#B9AC93",
        WaxSurfaceHex: "#3D3225",
        TableHeaderHex: "#2D2013",
        ReadonlyFieldHex: "#322820",
        SelectedRowHex: "#43331F",
        HoneyHex: "#F2A900",
        OnHoneyTextHex: "#2B1D0E",
        GreenFillHex: "#256B43",
        ReviewFillHex: "#9A3B0A",
        OnFillTextHex: "#FFF8E7",
        GreenInlineTextHex: "#6FD096",
        ReviewInlineTextHex: "#F19B6C",
        MutedFillHex: "#6B5A3E");
}

/// <summary>
/// Theme selection for the C-WIN-B screens. Kept framework-free (no MAUI types) so the test
/// project can compile and assert it on Linux CI; the MAUI-side adapter is
/// <c>StoreThemeColors</c> in the app project.
/// </summary>
public static class StorePageTheme
{
    /// <summary>Name of the theme, as used by the app's theme switch and the capture manifest.</summary>
    public const string LightName = "light";

    /// <summary>Name of the theme, as used by the app's theme switch and the capture manifest.</summary>
    public const string DarkName = "dark";

    /// <summary>
    /// Resolves the palette for a theme flag. Anything that is not explicitly dark (including
    /// "follow the system" before the platform reports a value) stays on the board light ladder,
    /// which is the approved default.
    /// </summary>
    public static StoreScreenPalette Resolve(bool isDark) => isDark ? StoreScreenPalette.Dark : StoreScreenPalette.Light;

    /// <summary>Normalizes a theme name (<c>light</c>/<c>dark</c>, any case) to the dark flag.</summary>
    public static bool IsDarkThemeName(string? themeName) =>
        !string.IsNullOrWhiteSpace(themeName) &&
        string.Equals(themeName.Trim(), DarkName, StringComparison.OrdinalIgnoreCase);

    /// <summary>Every distinct hex a screen can paint, per palette — the surface the tests sweep.</summary>
    public static IReadOnlyList<string> Hexes(StoreScreenPalette palette)
    {
        ArgumentNullException.ThrowIfNull(palette);
        return new[]
        {
            palette.PageHex,
            palette.CardHex,
            palette.CardHairlineHex,
            palette.FieldBorderHex,
            palette.PrimaryTextHex,
            palette.MutedDeepTextHex,
            palette.MutedTextHex,
            palette.WaxSurfaceHex,
            palette.TableHeaderHex,
            palette.ReadonlyFieldHex,
            palette.SelectedRowHex,
            palette.HoneyHex,
            palette.OnHoneyTextHex,
            palette.GreenFillHex,
            palette.ReviewFillHex,
            palette.OnFillTextHex,
            palette.GreenInlineTextHex,
            palette.ReviewInlineTextHex,
            palette.MutedFillHex
        };
    }

    /// <summary>True when <paramref name="hexColor"/> is one of the palette's colors (any case).</summary>
    public static bool ContainsHex(StoreScreenPalette palette, string? hexColor)
    {
        if (string.IsNullOrWhiteSpace(hexColor))
        {
            return false;
        }

        var normalized = hexColor.Trim().ToUpperInvariant();
        if (!normalized.StartsWith('#'))
        {
            normalized = "#" + normalized;
        }

        return Hexes(palette).Any(hex =>
            string.Equals(hex.ToUpperInvariant(), normalized, StringComparison.Ordinal));
    }

    /// <summary>Parses a <c>#RRGGBB</c> color so callers never need their own converter.</summary>
    public static (byte R, byte G, byte B) Parse(string hexColor) => UiColorContrast.ParseRgb(Normalize(hexColor));

    private static string Normalize(string hexColor) =>
        string.IsNullOrWhiteSpace(hexColor)
            ? throw new ArgumentException("Hex color must be non-empty.", nameof(hexColor))
            : hexColor.Trim().ToUpper(CultureInfo.InvariantCulture);
}
