using Microsoft.Maui.ApplicationModel;

namespace Kandoo.App;

/// <summary>
/// MAUI-side adapter over the framework-free <see cref="StorePageTheme"/> ladder: hands the
/// C-WIN-B screens <see cref="Color"/> values for the current theme and re-applies imperative
/// colors when the platform theme flips. XAML-driven colors switch on their own through the
/// <c>AppThemeBinding</c> pairs in <c>StoreTheme.xaml</c>; this type exists for the parts of the
/// screens that are built in C# (dynamic table rows, badges, chips, the selected row).
/// </summary>
internal static class StoreThemeColors
{
    /// <summary>Current platform theme; unknown/unspecified resolves to the approved light board.</summary>
    public static bool IsDark => Application.Current?.RequestedTheme == AppTheme.Dark;

    /// <summary>The resolved palette for the current theme.</summary>
    public static StoreScreenPalette Palette => StorePageTheme.Resolve(IsDark);

    public static Color Page => Resolve(palette => palette.PageHex);
    public static Color Card => Resolve(palette => palette.CardHex);
    public static Color CardHairline => Resolve(palette => palette.CardHairlineHex);
    public static Color FieldBorder => Resolve(palette => palette.FieldBorderHex);
    public static Color PrimaryText => Resolve(palette => palette.PrimaryTextHex);
    public static Color MutedDeepText => Resolve(palette => palette.MutedDeepTextHex);
    public static Color MutedText => Resolve(palette => palette.MutedTextHex);
    public static Color WaxSurface => Resolve(palette => palette.WaxSurfaceHex);
    public static Color TableHeader => Resolve(palette => palette.TableHeaderHex);
    public static Color ReadonlyField => Resolve(palette => palette.ReadonlyFieldHex);
    public static Color SelectedRow => Resolve(palette => palette.SelectedRowHex);
    public static Color Honey => Resolve(palette => palette.HoneyHex);
    public static Color OnHoneyText => Resolve(palette => palette.OnHoneyTextHex);
    public static Color GreenFill => Resolve(palette => palette.GreenFillHex);
    public static Color ReviewFill => Resolve(palette => palette.ReviewFillHex);
    public static Color OnFillText => Resolve(palette => palette.OnFillTextHex);
    public static Color GreenInlineText => Resolve(palette => palette.GreenInlineTextHex);
    public static Color ReviewInlineText => Resolve(palette => palette.ReviewInlineTextHex);
    public static Color MutedFill => Resolve(palette => palette.MutedFillHex);

    /// <summary>Resolves one hex of the current palette, e.g. a status badge's own hex.</summary>
    public static Color Resolve(Func<StoreScreenPalette, string> selector)
    {
        ArgumentNullException.ThrowIfNull(selector);
        return Color.FromArgb(selector(Palette));
    }
}
