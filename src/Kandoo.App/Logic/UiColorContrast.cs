using System.Globalization;

namespace Kandoo.App;

/// <summary>
/// Verified light and dark token palettes for Kandoo screens (UI-QUALITY-SPEC §1 &amp; §5.2; M-016).
/// Light tokens preserve the exact approved board colors (<c>docs/design/*.dc.html</c>);
/// Dark tokens derive from Kandoo's warm espresso/ink &amp; cream family so dark mode stays
/// preserved and passes WCAG 2.1 (&gt;= 4.5:1 body/button/badge text, &gt;= 3.0:1 controls/borders).
/// </summary>
public sealed record UiThemePalette(
    string PageBackgroundHex,
    string CardBackgroundHex,
    string WaxSurfaceHex,
    string TableHeaderBackgroundHex,
    string ReadonlyInputBackgroundHex,
    string PrimaryTextHex,
    string MutedTextHex,
    string SecondaryMutedTextHex,
    string CardBorderHex,
    string InputBorderHex,
    string HoneyHex,
    string HoneyTextHex,
    string GreenBadgeHex,
    string GreenBadgeTextHex,
    string GreenInlineTextHex,
    string ReviewBadgeHex,
    string ReviewBadgeTextHex,
    string ReviewInlineTextHex,
    string CheckBoxTintHex,
    string TitleBarBackgroundHex,
    string TitleBarForegroundHex)
{
    public static UiThemePalette Light { get; } = new(
        PageBackgroundHex: "#FFF8E7",
        CardBackgroundHex: "#FFFFFF",
        WaxSurfaceHex: "#F5E9C8",
        TableHeaderBackgroundHex: "#FAF7EE",
        ReadonlyInputBackgroundHex: "#FAF5E6",
        PrimaryTextHex: "#2B1D0E",
        MutedTextHex: "#5A4630",
        SecondaryMutedTextHex: "#6B5A3E",
        CardBorderHex: "#F0E4C2",
        InputBorderHex: "#C9B88E",
        HoneyHex: "#F2A900",
        HoneyTextHex: "#2B1D0E",
        GreenBadgeHex: "#256B43",
        GreenBadgeTextHex: "#FFF8E7",
        GreenInlineTextHex: "#256B43",
        ReviewBadgeHex: "#9A3B0A",
        ReviewBadgeTextHex: "#FFF8E7",
        ReviewInlineTextHex: "#9A3B0A",
        CheckBoxTintHex: "#256B43",
        TitleBarBackgroundHex: "#2B1D0E",
        TitleBarForegroundHex: "#FFF8E7");

    public static UiThemePalette Dark { get; } = new(
        PageBackgroundHex: "#1C140B",
        CardBackgroundHex: "#261B10",
        WaxSurfaceHex: "#332415",
        TableHeaderBackgroundHex: "#2D2013",
        ReadonlyInputBackgroundHex: "#21170E",
        PrimaryTextHex: "#FFF8E7",
        MutedTextHex: "#D8C7A6",
        SecondaryMutedTextHex: "#C9B896",
        CardBorderHex: "#5C472E",
        InputBorderHex: "#8F7653",
        HoneyHex: "#F2A900",
        HoneyTextHex: "#2B1D0E",
        GreenBadgeHex: "#256B43",
        GreenBadgeTextHex: "#FFF8E7",
        GreenInlineTextHex: "#6FD096",
        ReviewBadgeHex: "#9A3B0A",
        ReviewBadgeTextHex: "#FFF8E7",
        ReviewInlineTextHex: "#FF9E6D",
        CheckBoxTintHex: "#6FD096",
        TitleBarBackgroundHex: "#1C140B",
        TitleBarForegroundHex: "#FFF8E7");
}

/// <summary>
/// Framework-free WCAG 2.1 contrast, window-title, and brand-asset helpers for
/// UI-QUALITY-SPEC §1, §4, and §5.2 verification across Kandoo.App and Kandoo.App.Tests.
/// </summary>
public static class UiColorContrast
{
    public const string AppTitlePersian = "فاکتور دیجیتال کندو";

    /// <summary>
    /// Computes the WCAG 2.1 contrast ratio (1.0 to 21.0) between two opaque sRGB hex colors
    /// (<c>#RRGGBB</c> or <c>#AARRGGBB</c>).
    /// </summary>
    public static double ComputeContrastRatio(string foregroundHex, string backgroundHex)
    {
        var l1 = ComputeRelativeLuminance(foregroundHex);
        var l2 = ComputeRelativeLuminance(backgroundHex);
        var lighter = Math.Max(l1, l2);
        var darker = Math.Min(l1, l2);
        return (lighter + 0.05) / (darker + 0.05);
    }

    public static double ComputeRelativeLuminance(string hexColor)
    {
        var (r, g, b) = ParseRgb(hexColor);
        return 0.2126 * LinearizeChannel(r)
             + 0.7152 * LinearizeChannel(g)
             + 0.0722 * LinearizeChannel(b);
    }

    public static (byte R, byte G, byte B) ParseRgb(string hexColor)
    {
        if (string.IsNullOrWhiteSpace(hexColor))
        {
            throw new ArgumentException("Hex color must be non-empty.", nameof(hexColor));
        }

        var trimmed = hexColor.Trim();
        if (trimmed.StartsWith('#'))
        {
            trimmed = trimmed[1..];
        }

        if (trimmed.Length == 8)
        {
            trimmed = trimmed[2..];
        }

        if (trimmed.Length != 6 ||
            !byte.TryParse(trimmed.AsSpan(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var r) ||
            !byte.TryParse(trimmed.AsSpan(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var g) ||
            !byte.TryParse(trimmed.AsSpan(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var b))
        {
            throw new FormatException($"Unsupported hex color format: '{hexColor}'.");
        }

        return (r, g, b);
    }

    /// <summary>
    /// Formats a Windows page/window title per UI-QUALITY-SPEC §1 ("Title: app name plus page name").
    /// </summary>
    public static string FormatWindowTitle(string? pageTitle)
    {
        if (string.IsNullOrWhiteSpace(pageTitle))
        {
            return AppTitlePersian;
        }

        var trimmed = pageTitle.Trim();
        if (trimmed.Contains(AppTitlePersian, StringComparison.Ordinal))
        {
            return trimmed;
        }

        return $"{trimmed} — {AppTitlePersian}";
    }

    /// <summary>
    /// Resolves the owner-supplied golden hexagon PNG from <c>assets/brand/</c> or packaged app base directory
    /// when present (M-015 §3 / UI-QUALITY-SPEC §4). Returns <c>null</c> if not found on disk.
    /// </summary>
    public static string? TryResolveBrandLogoPath(string? searchStartDirectory = null)
    {
        string[] candidateFileNames =
        {
            "kandoo-logo-128.png",
            "kandoo-logo-64.png",
            "kandoo-logo-48.png",
            "kandoo-logo-256.png",
            "kandoo-logo.png"
        };

        var startDir = string.IsNullOrWhiteSpace(searchStartDirectory)
            ? AppContext.BaseDirectory
            : searchStartDirectory!;

        if (!string.IsNullOrWhiteSpace(startDir))
        {
            var current = new DirectoryInfo(startDir);
            for (var depth = 0; current is not null && depth < 8; depth++, current = current.Parent)
            {
                var brandDir = Path.Combine(current.FullName, "assets", "brand");
                if (Directory.Exists(brandDir))
                {
                    foreach (var name in candidateFileNames)
                    {
                        var candidate = Path.Combine(brandDir, name);
                        if (File.Exists(candidate))
                        {
                            return candidate;
                        }
                    }
                }
            }
        }

        return null;
    }

    private static double LinearizeChannel(byte channel)
    {
        var srgb = channel / 255.0;
        return srgb <= 0.04045
            ? srgb / 12.92
            : Math.Pow((srgb + 0.055) / 1.055, 2.4);
    }
}
