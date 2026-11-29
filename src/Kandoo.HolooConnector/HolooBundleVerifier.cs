using System.Globalization;
using System.IO;
using System.Security.Cryptography;

namespace Kandoo.HolooConnector;

/// <summary>
/// Verifies the Holoo CSV bundle against the canonical per-file SHA-256 acceptance table
/// (committed as bundle-sha256.tsv: relative_path | size_bytes | sha256).
/// </summary>
public sealed class BundleEntry
{
    public string RelativePath { get; init; } = string.Empty;
    public long SizeBytes { get; init; }
    public string Sha256 { get; init; } = string.Empty;
}

public sealed class VerifyFailure
{
    public string RelativePath { get; init; } = string.Empty;
    public string Reason { get; init; } = string.Empty;
}

public sealed class BundleVerifyResult
{
    public bool AllPass { get; init; }
    public IReadOnlyList<VerifyFailure> Failures { get; init; } = System.Array.Empty<VerifyFailure>();
}

public static class HolooBundleVerifier
{
    public static IReadOnlyList<BundleEntry> ReadManifest(string manifestPath)
    {
        if (string.IsNullOrWhiteSpace(manifestPath))
            throw new ArgumentException("Manifest path is required.", nameof(manifestPath));

        var manifestInfo = new FileInfo(manifestPath);
        if (manifestInfo.Exists && IsSymlinkOrReparsePoint(manifestInfo))
            throw new InvalidDataException("Manifest path cannot be a symbolic link or reparse point.");

        var entries = new List<BundleEntry>();
        foreach (var raw in File.ReadAllLines(manifestPath))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("relative_path", System.StringComparison.OrdinalIgnoreCase))
                continue;
            var parts = line.Split('|');
            if (parts.Length != 3)
                continue;
            entries.Add(new BundleEntry
            {
                RelativePath = parts[0].Trim(),
                SizeBytes = long.Parse(parts[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture),
                Sha256 = parts[2].Trim()
            });
        }
        return entries;
    }

    static string Sha256OfFile(string path)
    {
        using var sha = SHA256.Create();
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(sha.ComputeHash(stream)).ToLowerInvariant();
    }

    public static BundleVerifyResult Verify(string manifestPath, string bundleRoot)
    {
        if (string.IsNullOrWhiteSpace(bundleRoot))
            throw new ArgumentException("Bundle root is required.", nameof(bundleRoot));

        var fullRoot = Path.GetFullPath(bundleRoot);
        var rootInfo = new DirectoryInfo(fullRoot);
        if (rootInfo.Exists && IsSymlinkOrReparsePoint(rootInfo))
        {
            return new BundleVerifyResult
            {
                AllPass = false,
                Failures = new[]
                {
                    new VerifyFailure { RelativePath = ".", Reason = "symlink_or_reparse_point" }
                }
            };
        }

        var rootPrefix = fullRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        var pathComparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        var entries = ReadManifest(manifestPath);
        var failures = new List<VerifyFailure>();
        foreach (var entry in entries)
        {
            if (string.IsNullOrWhiteSpace(entry.RelativePath) ||
                Path.IsPathRooted(entry.RelativePath))
            {
                failures.Add(new VerifyFailure { RelativePath = entry.RelativePath, Reason = "path_traversal" });
                continue;
            }

            var fullPath = Path.GetFullPath(Path.Combine(fullRoot, entry.RelativePath));
            if (!fullPath.StartsWith(rootPrefix, pathComparison))
            {
                failures.Add(new VerifyFailure { RelativePath = entry.RelativePath, Reason = "path_traversal" });
                continue;
            }

            if (HasReparsePointAncestorWithinRoot(fullRoot, fullPath))
            {
                failures.Add(new VerifyFailure { RelativePath = entry.RelativePath, Reason = "symlink_or_reparse_point" });
                continue;
            }

            if (!File.Exists(fullPath))
            {
                failures.Add(new VerifyFailure { RelativePath = entry.RelativePath, Reason = "missing" });
                continue;
            }
            var info = new FileInfo(fullPath);
            if (IsSymlinkOrReparsePoint(info))
            {
                failures.Add(new VerifyFailure { RelativePath = entry.RelativePath, Reason = "symlink_or_reparse_point" });
                continue;
            }
            if (info.Length != entry.SizeBytes)
            {
                failures.Add(new VerifyFailure { RelativePath = entry.RelativePath, Reason = $"size {info.Length} != {entry.SizeBytes}" });
                continue;
            }
            var actual = Sha256OfFile(fullPath);
            if (!actual.Equals(entry.Sha256, System.StringComparison.OrdinalIgnoreCase))
            {
                failures.Add(new VerifyFailure { RelativePath = entry.RelativePath, Reason = $"sha256 {actual} != {entry.Sha256}" });
                continue;
            }
        }
        return new BundleVerifyResult { AllPass = failures.Count == 0, Failures = failures };
    }

    private static bool HasReparsePointAncestorWithinRoot(string fullRoot, string fullTargetPath)
    {
        var relative = Path.GetRelativePath(fullRoot, fullTargetPath);
        var segments = relative.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);
        var current = fullRoot;
        for (var i = 0; i < segments.Length - 1; i++)
        {
            current = Path.Combine(current, segments[i]);
            var dirInfo = new DirectoryInfo(current);
            if (dirInfo.Exists && IsSymlinkOrReparsePoint(dirInfo))
                return true;
        }

        return false;
    }

    private static bool IsSymlinkOrReparsePoint(FileSystemInfo info) =>
        (info.Attributes & FileAttributes.ReparsePoint) != 0 || info.LinkTarget is not null;
}
