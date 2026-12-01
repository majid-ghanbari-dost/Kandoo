using Microsoft.Maui.Controls;

namespace Kandoo.App;

/// <summary>
/// Theme palette for the customer screens (C-AND-CUST dark-mode work, dispatch 2026-12-01).
/// Light values are the BOARD values verbatim (M-016: the board wins — e.g. the nav gray
/// #8C7B5E and the stroke #E2D5AE are board colors and stay exactly as drawn).
/// Dark values come from the approved <see cref="UiThemePalette.Dark"/> tokens
/// (M-017 "existing theme tokens") — no new dark hexes are invented here.
/// </summary>
public sealed record CustomerScreenPalette(
    string PageBackgroundHex,
    string CardHex,
    string TextHex,
    string MutedHex,
    string NavLabelHex,
    string StrokeHex,
    string CardStrokeHex,
    string HoneyHex,
    string OnHoneyHex,
    string ReviewHex,
    string OnReviewHex,
    string ChipSurfaceHex,
    string ChipTextHex,
    string NavSurfaceHex)
{
    /// <summary>Board-verbatim light palette (docs/design/Customer-*.dc.html).</summary>
    public static CustomerScreenPalette Light { get; } = new(
        PageBackgroundHex: "#F5E9C8", // board page surface (Wax)
        CardHex: "#FFFFFF",           // board cards + inputs (nav bar = NavSurface)
        TextHex: "#2B1D0E",           // board primary text (Ink)
        MutedHex: "#5A4630",          // board muted text
        NavLabelHex: "#8C7B5E",       // board inactive nav label (Customer-Invoices-v2 .nv a)
        StrokeHex: "#E2D5AE",         // board input/nav strokes
        CardStrokeHex: "#E2D5AE",
        HoneyHex: "#F2A900",
        OnHoneyHex: "#2B1D0E",
        ReviewHex: "#9A3B0A",
        OnReviewHex: "#FFF8E7",
        ChipSurfaceHex: "#2B1D0E",           // filled «جدید» chip (ink surface)
        ChipTextHex: "#FFF8E7",
        NavSurfaceHex: UiThemePalette.Light.ChromeSurfaceHex);  // board nav/footer #FFF8E7

    /// <summary>Dark palette: approved UiThemePalette.Dark slots, one per semantic role.</summary>
    public static CustomerScreenPalette Dark { get; } = new(
        PageBackgroundHex: UiThemePalette.Dark.WaxSurfaceHex,
        CardHex: UiThemePalette.Dark.CardBackgroundHex,
        TextHex: UiThemePalette.Dark.PrimaryTextHex,
        MutedHex: UiThemePalette.Dark.MutedTextHex,
        NavLabelHex: UiThemePalette.Dark.SecondaryMutedTextHex,
        StrokeHex: UiThemePalette.Dark.InputBorderHex,
        CardStrokeHex: UiThemePalette.Dark.CardBorderHex,
        HoneyHex: UiThemePalette.Dark.HoneyHex,
        OnHoneyHex: UiThemePalette.Dark.HoneyTextHex,
        ReviewHex: UiThemePalette.Dark.ReviewBadgeHex,
        OnReviewHex: UiThemePalette.Dark.ReviewBadgeTextHex,
        ChipSurfaceHex: UiThemePalette.Dark.TitleBarBackgroundHex,
        ChipTextHex: UiThemePalette.Dark.TitleBarForegroundHex,
        NavSurfaceHex: UiThemePalette.Dark.ChromeSurfaceHex);

    public static CustomerScreenPalette For(AppTheme theme) =>
        theme == AppTheme.Dark ? Dark : Light;

    public static CustomerScreenPalette Current =>
        For(Application.Current?.RequestedTheme ?? AppTheme.Light);
}

/// <summary>
/// Applies a <see cref="CustomerScreenPalette"/> to a page's theme resource keys and
/// keeps them in sync with the application theme. Pages reference the keys with
/// {DynamicResource CS.*} so a theme switch re-renders without recreating the page.
/// </summary>
public static class CustomerScreenTheme
{
    public const string KeyPageBackground = "CS.PageBackground";
    public const string KeyCard = "CS.Card";
    public const string KeyText = "CS.Text";
    public const string KeyMuted = "CS.Muted";
    public const string KeyNavLabel = "CS.NavLabel";
    public const string KeyStroke = "CS.Stroke";
    public const string KeyCardStroke = "CS.CardStroke";
    public const string KeyHoney = "CS.Honey";
    public const string KeyOnHoney = "CS.OnHoney";
    public const string KeyReview = "CS.Review";
    public const string KeyOnReview = "CS.OnReview";
    public const string KeyChipSurface = "CS.ChipSurface";
    public const string KeyChipText = "CS.ChipText";
    public const string KeyNavSurface = "CS.NavSurface";

    /// <summary>Writes the palette into the page's resource dictionary.</summary>
    public static void Apply(ContentPage page, CustomerScreenPalette palette)
    {
        page.Resources[KeyPageBackground] = Color.FromArgb(palette.PageBackgroundHex);
        page.Resources[KeyCard] = Color.FromArgb(palette.CardHex);
        page.Resources[KeyText] = Color.FromArgb(palette.TextHex);
        page.Resources[KeyMuted] = Color.FromArgb(palette.MutedHex);
        page.Resources[KeyNavLabel] = Color.FromArgb(palette.NavLabelHex);
        page.Resources[KeyStroke] = Color.FromArgb(palette.StrokeHex);
        page.Resources[KeyCardStroke] = Color.FromArgb(palette.CardStrokeHex);
        page.Resources[KeyHoney] = Color.FromArgb(palette.HoneyHex);
        page.Resources[KeyOnHoney] = Color.FromArgb(palette.OnHoneyHex);
        page.Resources[KeyReview] = Color.FromArgb(palette.ReviewHex);
        page.Resources[KeyOnReview] = Color.FromArgb(palette.OnReviewHex);
        page.Resources[KeyChipSurface] = Color.FromArgb(palette.ChipSurfaceHex);
        page.Resources[KeyChipText] = Color.FromArgb(palette.ChipTextHex);
        page.Resources[KeyNavSurface] = Color.FromArgb(palette.NavSurfaceHex);
    }

    /// <summary>Applies the palette for the current application theme.</summary>
    public static void ApplyCurrent(ContentPage page) => Apply(page, CustomerScreenPalette.Current);
}
