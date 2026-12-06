namespace Kandoo.App;

/// <summary>
/// Style lookup that walks the page dictionary and then the app-level merged dictionaries.
/// A page's <c>Resources[key]</c> indexer does NOT walk up to
/// <c>Application.Current.Resources</c>: it throws <see cref="KeyNotFoundException"/> for
/// app-level styles such as CardStyle, which crashed the installed app (0xc000027b, stowed
/// WinRT exception) the first time the review queue bound rows. Found by the Stage-2
/// installed-app interaction evidence (CI run 46878537817, kandoo-2026-12-02.log).
/// Returns null instead of throwing so a missing style degrades to an unstyled element.
/// </summary>
internal static class KandooStyles
{
    public static Style? Find(VisualElement element, string key)
    {
        ArgumentNullException.ThrowIfNull(element);
        if (element.Resources.TryGetValue(key, out object? local) && local is Style localStyle)
        {
            return localStyle;
        }

        if (Application.Current?.Resources.TryGetValue(key, out object? shared) == true
            && shared is Style sharedStyle)
        {
            return sharedStyle;
        }

        System.Diagnostics.Debug.WriteLine($"KandooStyles: style '{key}' not found");
        return null;
    }
}
