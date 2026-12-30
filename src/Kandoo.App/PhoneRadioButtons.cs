#if ANDROID
namespace Kandoo.App;

/// <summary>
/// PO 2026-12-30 (screens 29-30): on the phone each radio button was drawn on an opaque box of
/// the opposite theme, so its text could not be read. The box is made transparent.
/// </summary>
internal static class PhoneRadioButtons
{
    public static void Apply(Page? page)
    {
        if (page is ContentPage { Content: IVisualTreeElement content })
        {
            Walk(content);
        }
    }

    private static void Walk(IVisualTreeElement element)
    {
        if (element is RadioButton radio)
        {
            radio.BackgroundColor = Colors.Transparent;
        }

        foreach (var child in element.GetVisualChildren())
        {
            Walk(child);
        }
    }
}
#endif
