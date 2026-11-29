// The app-specific outbox file is linked into this emulator-free test project.
// Its tests inject an isolated data directory, so this stub only satisfies the
// production constructor's MAUI storage reference during compilation.
namespace Microsoft.Maui.Storage;

internal static class FileSystem
{
    public static string AppDataDirectory => Path.GetTempPath();
}
