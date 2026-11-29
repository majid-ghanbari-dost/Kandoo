using System.Diagnostics;
using Kandoo.Core;

namespace Kandoo.App;

internal static class AppCrashReports
{
    private static readonly Lazy<CrashReportStore> LazyStore =
        new(() => new CrashReportStore(FileSystem.AppDataDirectory));
    private static readonly Lazy<OperationLogWriter> LazyLog =
        new(() => new OperationLogWriter(LogDirectory));
    private static int _registered;

    internal static CrashReportStore Store => LazyStore.Value;

    /// <summary>
    /// The log folder, resolved through <see cref="KandooDataPaths"/> so it is the same folder
    /// FIRST-RUN.txt names and the same one the Hub writes to (Decision 64) — not a second
    /// location that only this process knows about.
    /// </summary>
    internal static string LogDirectory
    {
        get
        {
            try
            {
                // DefaultDataRoot is already the resolved KandooDataPaths root (Decision 64).
                var root = new StoreLocalSettingsStore().DefaultDataRoot;
                return Path.Combine(root, "logs");
            }
            catch (Exception)
            {
                // Falling back keeps the log folder reachable when settings are unreadable.
                return Path.Combine(FileSystem.AppDataDirectory, "logs");
            }
        }
    }

    internal static OperationLogWriter Log => LazyLog.Value;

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
            Log.Error($"Crash/{source}", OperationLogWriter.Redact(exception.Message), exception);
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
