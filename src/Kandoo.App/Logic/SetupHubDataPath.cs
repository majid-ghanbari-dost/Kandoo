using System.Data.Common;
using Kandoo.Core;

namespace Kandoo.App;

/// <summary>Resolves the first-run Hub database without silently abandoning an older database.</summary>
public static class SetupHubDataPath
{
    /// <param name="dataDirectory">The owner's data folder (installer-recorded or the default).</param>
    /// <param name="hubDirectory">The folder Kandoo.Hub.exe lives in.</param>
    /// <param name="configuredDataDirectory">
    /// The folder the installer recorded (HKLM\SOFTWARE\Kandoo\DataDirectory). This is what
    /// distinguishes the two cases the legacy check must treat differently (M-025 evidence):
    /// <list type="bullet">
    /// <item>not configured (dev / manual run): a stale <c>kandoo-hub.db</c> in the Hub folder may be
    /// the only database, so refuse rather than silently open an empty shop;</item>
    /// <item>configured (installed app): the owner's shop lives in that folder by definition, so a
    /// file the Hub left in its own folder is NOT the shop — the First-Run Setup (which passes it)
    /// and the app-launched Hub must keep working. The installer smoke hit exactly this: step 3
    /// runs the Hub from {install}\hub with defaults, which creates kandoo-hub.db there, and every
    /// later app launch was then refused.</item>
    /// </list>
    /// </param>
    public static string Resolve(
        string dataDirectory,
        string hubDirectory,
        string? configuredDataDirectory = null)
    {
        if (string.IsNullOrWhiteSpace(dataDirectory) || !Path.IsPathFullyQualified(dataDirectory))
            throw new ArgumentException("مسیر داده فروشگاه باید کامل و مطلق باشد.", nameof(dataDirectory));
        if (string.IsNullOrWhiteSpace(hubDirectory) || !Path.IsPathFullyQualified(hubDirectory))
            throw new ArgumentException("مسیر نصب هاب باید کامل و مطلق باشد.", nameof(hubDirectory));

        var installDirectory = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(hubDirectory)))
            ?? throw new ArgumentException("مسیر نصب هاب معتبر نیست.", nameof(hubDirectory));
        var safePaths = KandooDataPaths.Resolve(dataDirectory, installDirectory);
        var path = safePaths.DatabasePath;
        var legacy = Path.GetFullPath(Path.Combine(hubDirectory, "kandoo-hub.db"));
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var provisionedByInstaller = !string.IsNullOrWhiteSpace(configuredDataDirectory) &&
            string.Equals(
                Path.TrimEndingDirectorySeparator(Path.GetFullPath(configuredDataDirectory.Trim())),
                Path.TrimEndingDirectorySeparator(Path.GetFullPath(dataDirectory)),
                comparison);
        if (!provisionedByInstaller && !string.Equals(path, legacy, comparison) && File.Exists(legacy))
        {
            // Do not guess which file contains the owner's data or copy a live SQLite database.
            throw new InvalidOperationException(
                "پایگاه داده قدیمی در پوشه هاب وجود دارد. برای جلوگیری از باز شدن فروشگاه خالی، انتقال داده باید بررسی شود: " + legacy);
        }
        return path;
    }

    public static string ConnectionString(string databasePath)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !Path.IsPathFullyQualified(databasePath))
            throw new ArgumentException("مسیر پایگاه داده باید کامل و مطلق باشد.", nameof(databasePath));
        var builder = new DbConnectionStringBuilder
        {
            ["Data Source"] = databasePath,
            ["Pooling"] = false
        };
        return builder.ConnectionString;
    }
}
