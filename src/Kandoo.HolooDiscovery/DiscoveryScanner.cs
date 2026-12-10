namespace Kandoo.HolooDiscovery;

public static class DiscoveryScanner
{
    private static readonly HashSet<string> DatabaseExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mdb", ".accdb", ".mdf", ".fdb", ".db", ".dbf", ".sqlite"
    };

    public static DiscoveryResult Scan(
        string mode,
        IEnumerable<InstalledProgram> programs,
        IEnumerable<string> sqlInstanceNames)
    {
        var programRows = programs
            .OrderBy(row => row.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(row => row.InstallFolder, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var folders = programRows
            .Select(row => row.InstallFolder)
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(Path.GetFullPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var databases = new List<CandidateDatabase>();
        foreach (var folder in folders)
        {
            var folderInfo = new DirectoryInfo(folder);
            if (!folderInfo.Exists ||
                (folderInfo.Attributes & FileAttributes.ReparsePoint) != 0 ||
                folderInfo.LinkTarget is not null)
            {
                continue;
            }

            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint,
                MatchCasing = MatchCasing.PlatformDefault
            };
            foreach (var path in Directory.EnumerateFiles(folder, "*", options))
            {
                if (!DatabaseExtensions.Contains(Path.GetExtension(path)))
                {
                    continue;
                }

                var metadata = new FileInfo(path);
                if ((metadata.Attributes & FileAttributes.ReparsePoint) != 0)
                {
                    continue;
                }

                databases.Add(new CandidateDatabase(
                    metadata.FullName,
                    metadata.Length,
                    metadata.LastWriteTimeUtc));
            }
        }

        return new DiscoveryResult(
            mode,
            programRows,
            folders,
            databases.OrderBy(row => row.Path, StringComparer.OrdinalIgnoreCase).ToArray(),
            sqlInstanceNames
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                .ToArray());
    }

    internal static string NormalizeInstallFolder(string? installLocation, string? displayIcon)
    {
        var cleaned = installLocation?.Trim().Trim('"').Trim() ?? string.Empty;
        if (cleaned.Length > 0)
        {
            try
            {
                return Path.GetFullPath(cleaned);
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
            {
                // Fall back to DisplayIcon when InstallLocation contains malformed characters.
            }
        }

        return FolderFromDisplayIcon(displayIcon);
    }

    private static string FolderFromDisplayIcon(string? displayIcon)
    {
        if (string.IsNullOrWhiteSpace(displayIcon)) return string.Empty;
        var path = displayIcon.Trim().Trim('"');
        var comma = path.LastIndexOf(',');
        if (comma > 1) path = path[..comma];
        try
        {
            return Directory.Exists(path)
                ? Path.GetFullPath(path)
                : Path.GetDirectoryName(Path.GetFullPath(path)) ?? string.Empty;
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return string.Empty;
        }
    }
}
