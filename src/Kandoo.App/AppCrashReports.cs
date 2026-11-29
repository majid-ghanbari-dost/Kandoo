using System.Diagnostics;

namespace Kandoo.App;

internal static class AppCrashReports
{
    private static readonly Lazy<CrashReportStore> LazyStore =
        new(CreateDefaultStore);
    private static int _registered;

    internal static CrashReportStore Store => LazyStore.Value;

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
            Debug.WriteLine($"KANDOO_CRASH source={source} {CrashReportStore.RedactSecrets(exception.ToString())}");
#if ANDROID
            Android.Util.Log.Error("KandooCrash", $"source={source}\n{CrashReportStore.RedactSecrets(exception.ToString())}");
#endif
        }
        catch
        {
            // A crash handler must never create a second unhandled exception.
        }
    }

    internal static string RecordHandledError(
        string source,
        Exception exception,
        HubConnectionSettings? settings = null)
    {
        try
        {
            return Store.RecordDiagnostic(
                source,
                exception,
                hubBaseUrl: settings?.BaseUrl,
                storeId: settings?.StoreId,
                appVersion: TryGetAppVersion());
        }
        catch
        {
            return CrashReportStore.FormatDiagnostic(
                source,
                exception,
                DateTimeOffset.UtcNow,
                logsDirectory: string.Empty,
                hubBaseUrl: settings?.BaseUrl,
                storeId: settings?.StoreId);
        }
    }

    internal static string LoadSummaryBundle(HubConnectionSettings? settings = null)
    {
        try
        {
            return Store.LoadDiagnosticBundle(
                appVersion: TryGetAppVersion(),
                hubBaseUrl: settings?.BaseUrl,
                storeId: settings?.StoreId);
        }
        catch (Exception ex)
        {
            return CrashReportStore.FormatDiagnostic(
                "Diagnostics",
                ex,
                DateTimeOffset.UtcNow,
                logsDirectory: string.Empty);
        }
    }

    private static CrashReportStore CreateDefaultStore()
    {
        var appDataDir = FileSystem.AppDataDirectory;
#if WINDOWS
        var installedRoot = StoreLocalSettingsStore.ResolveInstalledDataRoot(TryReadRegistryDataDirectory());
        var logsDir = Path.Combine(installedRoot, "logs");
        return new CrashReportStore(installedRoot, logsDirectory: logsDir);
#else
        return new CrashReportStore(appDataDir, logsDirectory: Path.Combine(appDataDir, "logs"));
#endif
    }

    private static string? TryGetAppVersion()
    {
        try
        {
            return $"{AppInfo.Current.VersionString} ({AppInfo.Current.BuildString})";
        }
        catch
        {
            return typeof(AppCrashReports).Assembly.GetName().Version?.ToString();
        }
    }

#if WINDOWS
    private static string? TryReadRegistryDataDirectory()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Kandoo");
            var value = key?.GetValue("DataDirectory") as string;
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
        catch
        {
            return null;
        }
    }
#endif
}
