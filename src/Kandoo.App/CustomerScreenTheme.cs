using Microsoft.Maui.Controls;

namespace Kandoo.App;

/// <summary>
/// Applies a <see cref="CustomerScreenPalette"/> to a page's theme resource keys and keeps
/// them in sync with the application theme. Pages reference the keys with {DynamicResource
/// CS.*} so a theme switch re-renders without recreating the page (dark-mode requirement).
/// </summary>
public static class CustomerScreenTheme
{
    public const string KeyPageBackground = "CS.PageBackground";
    public const string KeyCard = "CS.Card";
    public const string KeyText = "CS.Text";
    public const string KeyMuted = "CS.Muted";
    public const string KeyNavLabel = "CS.NavLabel";
    public const string KeyNavIcon = "CS.NavIcon";
    public const string KeyStroke = "CS.Stroke";
    public const string KeyCardStroke = "CS.CardStroke";
    public const string KeyHoney = "CS.Honey";
    public const string KeyOnHoney = "CS.OnHoney";
    public const string KeyReview = "CS.Review";
    public const string KeyOnReview = "CS.OnReview";
    public const string KeyChipSurface = "CS.ChipSurface";
    public const string KeyChipText = "CS.ChipText";
    public const string KeyNavSurface = "CS.NavSurface";

    /// <summary>Board-verbatim light palette or approved dark slots for the given theme.</summary>
    public static CustomerScreenPalette PaletteFor(AppTheme theme) =>
        theme == AppTheme.Dark ? CustomerScreenPalette.Dark : CustomerScreenPalette.Light;

    /// <summary>Writes the palette into the page's resource dictionary.</summary>
    public static void Apply(ContentPage page, CustomerScreenPalette palette)
    {
        page.Resources[KeyPageBackground] = Color.FromArgb(palette.PageBackgroundHex);
        page.Resources[KeyCard] = Color.FromArgb(palette.CardHex);
        page.Resources[KeyText] = Color.FromArgb(palette.TextHex);
        page.Resources[KeyMuted] = Color.FromArgb(palette.MutedHex);
        page.Resources[KeyNavLabel] = Color.FromArgb(palette.NavLabelHex);
        page.Resources[KeyNavIcon] = Color.FromArgb(palette.NavIconHex);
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
    public static void ApplyCurrent(ContentPage page) =>
        Apply(page, PaletteFor(Application.Current?.RequestedTheme ?? AppTheme.Light));
}
