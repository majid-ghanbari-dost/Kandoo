namespace Kandoo.App;

/// <summary>
/// PO 2026-12-18 (screens 55-57): the search and address fields draw TWO frames, the page's
/// own rounded Border and the native WinUI TextBox border inside it. The Border is the frame
/// (it carries both themes), so on Windows an Entry that sits directly inside a Border loses
/// its native border. Entries NOT wrapped in a Border keep the native frame. Registered once
/// when the assembly loads, so MauiProgram stays untouched.
/// </summary>
internal static class WindowsEntryFrame
{
#if WINDOWS
    [System.Runtime.CompilerServices.ModuleInitializer]
    internal static void Register()
    {
        Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping("KandooBorderedEntry", (handler, view) =>
        {
            if (view is Entry { Parent: Border })
            {
                handler.PlatformView.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
            }
        });
    }
#endif
}
