using System.Diagnostics;
using System.IO;

namespace Kandoo.App;

/// <summary>
/// Minimal diagnostics available before MAUI/WinUI initialization. Never throws and writes
/// only to the user's local Kandoo log folder.
/// </summary>
internal static class WindowsStartupDiagnostics
{
    private static readonly object Gate = new();
    private static int _registered;

    private static string LogPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Kandoo", "logs", "windows-startup.log");

    internal static void Register()
    {
        if (Interlocked.Exchange(ref _registered, 1) != 0)
            return;

        Write("diagnostics.handlers.registered");
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            var exception = args.ExceptionObject as Exception
                ?? new InvalidOperationException("Unhandled non-Exception object.");
            Write("appdomain.unhandled", exception);
        };
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Write("taskscheduler.unobserved", args.Exception);
            args.SetObserved();
        };
    }

    internal static void Write(string stage, Exception? exception = null)
    {
        try
        {
            var detail = exception is null
                ? string.Empty
                : $" type={exception.GetType().FullName} hr=0x{exception.HResult:X8}{Environment.NewLine}{exception}";
            var line = $"{DateTimeOffset.UtcNow:O} {stage}{detail}{Environment.NewLine}";
            lock (Gate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
                File.AppendAllText(LogPath, line);
            }
            Debug.WriteLine($"KANDOO_WINDOWS_STARTUP {stage}");
        }
        catch
        {
            // Diagnostics must never prevent the application from starting or shutting down.
        }
    }
}
