using System.Data.Common;
using Kandoo.Core;

namespace Kandoo.App;

/// <summary>Resolves the first-run Hub database without silently abandoning an older database.</summary>
public static class SetupHubDataPath
{
    public static string Resolve(string dataDirectory, string hubDirectory)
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
        if (!string.Equals(path, legacy, comparison) && File.Exists(legacy))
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
