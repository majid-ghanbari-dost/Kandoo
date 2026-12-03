using System.Diagnostics;
using System.IO;
using Kandoo.Core;

namespace Kandoo.App;

internal static class AppCrashReports
{
    private static readonly Lazy<CrashReportStore> LazyStore =
        new(() => new CrashReportStore(FileSystem.AppDataDirectory));
    private static readonly Lazy<OperationLogWriter?> LazyLog = new(CreateLogWriter);
    private static int _registered;

    internal static CrashReportStore Store => LazyStore.Value;

    /// <summary>
    /// The shared <c>&lt;KandooDataRoot&gt;\logs</c> writer, or null when the data root cannot be
    /// resolved. Q-REVIEW-PR60-2 finding 2: an unhandled crash went only to
    /// <c>FileSystem.AppDataDirectory\last-crash.txt</c>, which is a different place from the log
    /// folder Settings shows and FIRST-RUN.txt names, so "check the log folder" after a crash
    /// found nothing. Now the crash is also written where the user is told to look.
    /// </summary>
    internal static OperationLogWriter? Log => LazyLog.Value;

    private static OperationLogWriter? CreateLogWriter()
    {
        try
        {
            return new OperationLogWriter(StorePageDiagnostics.ResolveDefaultLogsDirectory());
        }
        catch (Exception exception) when (exception is ArgumentException or IOException
            or UnauthorizedAccessException or NotSupportedException)
        {
            // The single-report file above still works; a crash handler must never throw.
            return null;
        }
    }

    internal static void RegisterGlobalHandlers()
    {
        if (Interlocked.Exchange(ref _registered, 1) != 0)
        {
            return;
        }

        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            var exception = args.ExceptionObject as Exception ?? new InvalidOperationException(
                $"Non-Exception crash object: {args.ExceptionObject?.GetType().FullName ?? "null"}");
            Record("AppDomain", exception);
        };
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Record("TaskScheduler", args.Exception);
            args.SetObserved();
        };
    }

    /// <summary>
    /// Writes one redacted NOTE line to the daily operation log so harnesses (and support)
    /// can trace navigation/shell transitions without a debugger. Never throws.
    /// </summary>
    internal static void LogNote(string component, string message)
    {
        try
        {
            Log?.Write("NOTE", component, message);
        }
        catch (Exception failure)
        {
            Debug.WriteLine($"KANDOO_LOG_NOTE_FAILED {failure}");
        }
    }

    internal static void Record(string source, Exception exception)
    {
        try
        {
            Store.Record(source, exception);
        }
        catch (Exception persistenceFailure)
        {
            Debug.WriteLine($"KANDOO_CRASH_PERSIST_FAILED {persistenceFailure}");
        }

        try
        {
            // FormatLine inside the writer redacts, so a message carrying a token or a phone
            // number does not reach disk here either. The HResult stays in the line: for a bare
            // WinUI COMException the message is empty, and 0x80004005 vs 0x8001010E is the
            // difference between "unknown" and "wrong thread".
            Log?.Write("ERROR", "Crash/" + source,
                $"unhandled exception hr=0x{exception.HResult:X8}", exception);
        }
        catch (Exception logFailure)
        {
            Debug.WriteLine($"KANDOO_LOG_FAILED {logFailure}");
        }

        try
        {
            // The one-line entry cannot carry a stack trace; drop the full detail next to the
            // daily log so "check the log folder" shows the actual crash, not just its type.
            var logsDirectory = StorePageDiagnostics.ResolveDefaultLogsDirectory();
            System.IO.Directory.CreateDirectory(logsDirectory);
            File.WriteAllText(
                Path.Combine(logsDirectory, "last-crash-detail.txt"),
                CrashReportStore.Format(source, exception, DateTimeOffset.UtcNow));
        }
        catch (Exception detailFailure)
        {
            Debug.WriteLine($"KANDOO_CRASH_DETAIL_FAILED {detailFailure}");
        }

        try
        {
            Debug.WriteLine($"KANDOO_CRASH source={source} {exception}");
#if ANDROID
            Android.Util.Log.Error("KandooCrash", $"source={source}\n{exception}");
#endif
        }
        catch
        {
            // A crash handler must never create a second unhandled exception.
        }
    }
}
