namespace Kandoo.App;

/// <summary>
/// Theme palette for the customer screens (C-AND-CUST dark-mode work, dispatch 2026-12-01).
/// Light values are the BOARD values verbatim (M-016: the board wins — e.g. the nav gray
/// #8C7B5E and the stroke #E2D5AE are board colors and stay exactly as drawn).
/// Dark values come from the approved <see cref="UiThemePalette.Dark"/> tokens
/// (M-017 "existing theme tokens") — no new dark hexes are invented here.
/// This record is plain data so the app-tests project (net8.0, no MAUI) can pin it.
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
        ChipSurfaceHex: "#2B1D0E",    // filled «جدید» chip (ink surface)
        ChipTextHex: "#FFF8E7",
        NavSurfaceHex: UiThemePalette.Light.PageBackgroundHex); // board nav/footer #FFF8E7 (cream chrome)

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
        NavSurfaceHex: UiThemePalette.Dark.PageBackgroundHex);
}
