using System.Diagnostics;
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
            // number does not reach disk here either.
            Log?.Write("ERROR", "Crash/" + source, "unhandled exception", exception);
        }
        catch (Exception logFailure)
        {
            Debug.WriteLine($"KANDOO_LOG_FAILED {logFailure}");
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
