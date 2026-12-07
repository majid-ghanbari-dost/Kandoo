namespace Kandoo.App;

/// <summary>
/// Theme palette for the customer screens (C-AND-CUST dark-mode work, dispatch 2026-12-01).
/// Light values are the BOARD values verbatim (M-016: the board wins — e.g. the white nav bar
/// and the stroke #E2D5AE stay exactly as drawn). ONE exception: the board's nav gray #8C7B5E
/// (4.11:1 on the white nav bar) is superseded by M-030 §2 — every stepper/tab label reaches
/// 4.5:1 with active=primary / others=secondary, so the inactive nav pair reads MutedDeep. Dark values are the SHARED ladder from <c>Resources/DesignTokens.xaml</c>
/// (#123, C-DESIGN-owned) so the customer screens and the store screens are one dark app —
/// C-HOLOO review of PR #121 finding 2. No new dark hexes are invented here; every dark
/// value is pinned equal to its DesignTokens key by CustomerInvoiceDarkModeTests.
/// This record is plain data so the app-tests project (net8.0, no MAUI) can pin it.
/// </summary>
public sealed record CustomerScreenPalette(
    string PageBackgroundHex,
    string CardHex,
    string TextHex,
    string MutedHex,
    string NavLabelHex,
    string NavIconHex,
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
        CardHex: "#FFFFFF",           // board cards + inputs
        TextHex: "#2B1D0E",           // board primary text (Ink)
        MutedHex: "#5A4630",          // board muted text (MutedDeep)
        // M-030 §2 (2026-12-07) SUPERSEDES the board nav gray #8C7B5E (4.11:1 on the white nav
        // bar): every stepper/tab label must reach 4.5:1 with active=primary / others=secondary.
        NavLabelHex: "#5A4630",       // MutedDeep (secondary) — 8.92:1 on the white nav bar
        NavIconHex: "#5A4630",        // paired with the label (icon alone only needed 3:1)
        StrokeHex: "#E2D5AE",         // board input/nav strokes
        CardStrokeHex: "#E2D5AE",
        HoneyHex: "#F2A900",
        OnHoneyHex: "#2B1D0E",        // ink on honey (banner + honey button labels)
        ReviewHex: "#9A3B0A",         // review badge surface / gaps title
        OnReviewHex: "#FFF8E7",
        ChipSurfaceHex: "#2B1D0E",    // filled «جدید» chip (ink surface)
        ChipTextHex: "#FFF8E7",
        NavSurfaceHex: "#FFFFFF");    // board .nv{background:#fff} (nav/footer bar)

    /// <summary>Dark palette: the shared DesignTokens.xaml dark ladder, one role per token.</summary>
    public static CustomerScreenPalette Dark { get; } = new(
        PageBackgroundHex: "#1F1710", // DarkPage
        CardHex: "#2A221C",           // DarkCard
        TextHex: "#F4EBDD",           // DarkText
        MutedHex: "#B9AC93",          // DarkMuted
        NavLabelHex: "#CDBC9F",       // DarkMutedDeep (M-030 §2 secondary) — 9.50:1 on DarkPage
        NavIconHex: "#CDBC9F",        // paired with the label
        StrokeHex: "#8C7A68",         // DarkBorder
        CardStrokeHex: "#3D3225",     // DarkWax (nav hairline, main's mapping)
        HoneyHex: "#F2A900",          // Honey (same token both themes)
        OnHoneyHex: "#2B1D0E",        // Ink (same token both themes)
        ReviewHex: "#F19B6C",         // DarkReview (gaps title text on dark)
        // Dark badge text: the light-theme cream #FFF8E7 sits at 2.06:1 on the light-orange
        // DarkReview surface — below 4.5:1. Dark mode inverts badge text to the shared ink
        // (#2B1D0E, 7.51:1), exactly as the honey button already does (OnHoneyHex below).
        OnReviewHex: "#2B1D0E",
        ChipSurfaceHex: "#F4EBDD",    // «جدید» chip inverts on dark cards (DarkText fill)
        ChipTextHex: "#2B1D0E",
        NavSurfaceHex: "#2A221C");    // DarkCard (nav/footer surface, main's mapping)
}
