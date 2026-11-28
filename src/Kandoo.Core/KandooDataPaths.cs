namespace Kandoo.Core;

/// <summary>
/// Where a Kandoo installation keeps its data, and how an upgrade must treat it.
/// </summary>
/// <remarks>
/// The installer used to place everything under <c>%ProgramData%\Kandoo</c>, which is per-machine:
/// two Windows accounts on the same PC shared one database, and the Setup wizard had no way to
/// move data to a drive with room or to a folder the user backs up themselves. The wizard now asks
/// for a data folder, and both the app and the Hub resolve it through this type so there is exactly
/// one answer to "where is my data" instead of one per component.
///
/// The rules that make an upgrade safe, and that the tests pin down:
/// - a per-user default (<c>%LOCALAPPDATA%\Kandoo</c>) unless the machine owner chooses otherwise;
/// - the data folder may never live inside the install folder, because uninstalling removes the
///   install folder and would take the user's invoices with it;
/// - the data folder survives an uninstall, and an upgrade never deletes it.
/// </remarks>
public sealed class KandooDataPaths
{
    public const string DefaultFolderName = "Kandoo";

    private KandooDataPaths(string root, string installDirectory)
    {
        Root = root;
        InstallDirectory = installDirectory;
    }

    /// <summary>Absolute path of the data root. Never inside <see cref="InstallDirectory"/>.</summary>
    public string Root { get; }

    /// <summary>Absolute path of the program folder, used only for the containment check.</summary>
    public string InstallDirectory { get; }

    public string DatabasePath => Path.Combine(Root, "hub.db");
    public string LogsDirectory => Path.Combine(Root, "logs");
    public string BackupsDirectory => Path.Combine(Root, "backups");
    public string CapturesDirectory => Path.Combine(Root, "captures");
    public string RunbookPath => Path.Combine(Root, "FIRST-RUN.txt");

    public string HubConnectionString => $"Data Source={DatabasePath};Pooling=False";

    /// <summary>
    /// The default per-user data folder: <c>%LOCALAPPDATA%\Kandoo</c>. Falls back to the
    /// per-machine location only when no local application data folder is defined (a service
    /// account with no profile), because a Hub that cannot resolve a folder cannot start at all.
    /// </summary>
    public static string DefaultRoot(string? localApplicationData = null)
    {
        var baseDirectory = localApplicationData;
        if (string.IsNullOrWhiteSpace(baseDirectory))
        {
            baseDirectory = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        }

        if (string.IsNullOrWhiteSpace(baseDirectory))
        {
            baseDirectory = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        }

        return Path.Combine(baseDirectory, DefaultFolderName);
    }

    /// <summary>
    /// Resolves and validates the data root for an installation.
    /// </summary>
    /// <param name="requestedRoot">What the Setup wizard stored; null or blank means the default.</param>
    /// <param name="installDirectory">Where the program files are, so containment can be refused.</param>
    public static KandooDataPaths Resolve(string? requestedRoot, string installDirectory)
    {
        if (string.IsNullOrWhiteSpace(installDirectory))
        {
            throw new ArgumentException("The install directory is required.", nameof(installDirectory));
        }

        var install = Path.TrimEndingDirectorySeparator(Path.GetFullPath(installDirectory));
        var root = string.IsNullOrWhiteSpace(requestedRoot)
            ? DefaultRoot()
            : requestedRoot.Trim();
        root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));

        if (IsSameOrInside(root, install))
        {
            throw new ArgumentException(
                "The Kandoo data folder must be outside the install folder; uninstalling removes the install folder.",
                nameof(requestedRoot));
        }

        return new KandooDataPaths(root, install);
    }

    /// <summary>
    /// True when <paramref name="candidate"/> is <paramref name="parent"/> or sits inside it.
    /// Case-insensitive and separator-agnostic, because Windows paths are.
    /// </summary>
    public static bool IsSameOrInside(string candidate, string parent)
    {
        var a = Path.TrimEndingDirectorySeparator(Path.GetFullPath(candidate));
        var b = Path.TrimEndingDirectorySeparator(Path.GetFullPath(parent));
        if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        return a.StartsWith(b + Path.DirectorySeparatorChar, comparison)
            || a.StartsWith(b + Path.AltDirectorySeparatorChar, comparison);
    }

    /// <summary>
    /// Creates the data folders if they are missing. Idempotent: an upgrade calls this on a folder
    /// that already holds a database and nothing is touched.
    /// </summary>
    /// <returns>The folders that did not exist before this call, for the first-run report.</returns>
    public IReadOnlyList<string> EnsureCreated()
    {
        var created = new List<string>();
        foreach (var directory in new[] { Root, LogsDirectory, BackupsDirectory, CapturesDirectory })
        {
            if (!Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
                created.Add(directory);
            }
        }

        return created;
    }

    /// <summary>
    /// What the Setup wizard needs to show on its data page, and what an upgrade must report:
    /// whether this is a first run, whether an existing database will be kept, and how big it is.
    /// </summary>
    public KandooDataProbe Probe()
    {
        var databaseExists = File.Exists(DatabasePath);
        long bytes = 0;
        if (databaseExists)
        {
            try
            {
                bytes = new FileInfo(DatabasePath).Length;
            }
            catch (IOException)
            {
                bytes = 0;
            }
        }

        var backupCount = 0;
        if (Directory.Exists(BackupsDirectory))
        {
            try
            {
                backupCount = Directory.GetFiles(BackupsDirectory, "kandoo-hub-*.db").Length;
            }
            catch (IOException)
            {
                backupCount = 0;
            }
        }

        return new KandooDataProbe(
            Root,
            DatabaseExists: databaseExists,
            DatabaseBytes: bytes,
            BackupCount: backupCount,
            IsFirstRun: !databaseExists);
    }
}

public sealed record KandooDataProbe(
    string Root,
    bool DatabaseExists,
    long DatabaseBytes,
    int BackupCount,
    bool IsFirstRun);
