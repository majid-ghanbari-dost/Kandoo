using System.Diagnostics;
using Xunit;

namespace Kandoo.HolooDiscovery.Tests;

public sealed class DiscoveryAndConsoleTests
{
    [Fact]
    public void SyntheticDemoDiscoversMetadataAndWritesExactlyOneReport()
    {
        using var sandbox = new TestSandbox();
        var root = sandbox.CreateFixture();
        var reportDirectory = Path.Combine(sandbox.Root, "reports");
        Directory.CreateDirectory(reportDirectory);
        var report = Path.Combine(reportDirectory, "selected.txt");
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exit = ConsoleApp.Run(["demo", "--sandbox", root, "--report", report], output, error);

        Assert.Equal(0, exit);
        Assert.Equal(string.Empty, error.ToString());
        Assert.Single(Directory.GetFiles(reportDirectory));
        var text = File.ReadAllText(report);
        Assert.Contains("هلو نمونه", text);
        Assert.Contains("sample.mdb", text);
        Assert.Contains("size_bytes=8", text);
        Assert.Contains("HOLOOSAMPLE", text);
        Assert.Contains("magic_hex=504B0304000001000203040506070809", text);
        Assert.DoesNotContain("ignore.txt", text);
    }

    [Fact]
    public void LiveBackupWithoutConsentIsRejectedBeforeReadingOrWriting()
    {
        using var sandbox = new TestSandbox();
        var report = Path.Combine(sandbox.Root, "must-not-exist.txt");
        var missingBackup = Path.Combine(sandbox.Root, "real-look-alike.bak");
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exit = ConsoleApp.Run(["inspect", "--file", missingBackup, "--report", report], output, error);

        Assert.Equal(2, exit);
        Assert.False(File.Exists(report));
        Assert.Contains("blocked", error.ToString());
    }

    [Fact]
    public void SyntheticInstallFolderCannotEscapeSandbox()
    {
        using var sandbox = new TestSandbox();
        var root = sandbox.CreateFixture();
        File.WriteAllText(Path.Combine(root, "programs.json"),
            "[{\"name\":\"هلو نمونه\",\"install_folder\":\"..\",\"version\":\"demo\"}]");
        var report = Path.Combine(sandbox.Root, "escape.txt");
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exit = ConsoleApp.Run(["demo", "--sandbox", root, "--report", report], output, error);

        Assert.Equal(2, exit);
        Assert.False(File.Exists(report));
        Assert.Contains("inside the sandbox", error.ToString());
    }

    [Fact]
    public void DefaultReportIsBesideExecutable()
    {
        Assert.Equal(
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(AppContext.BaseDirectory)),
            Path.TrimEndingDirectorySeparator(Path.GetDirectoryName(ReportWriter.DefaultPath)!));
    }

    [Fact]
    public void InspectWithExplicitLiveConsentWritesSingleReportAndExitsZero()
    {
        using var sandbox = new TestSandbox();
        var root = sandbox.CreateFixture();
        var backupFile = SyntheticProbe.BackupPath(root);
        var report = Path.Combine(sandbox.Root, "inspect-report.txt");
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exit = ConsoleApp.Run(
            ["inspect", "--file", backupFile, "--live", "--manager-consent-granted", "--report", report],
            output,
            error);

        Assert.Equal(0, exit);
        Assert.Equal(string.Empty, error.ToString());
        Assert.Contains("C52 PASS mode=backup-inspection", output.ToString());
        Assert.True(File.Exists(report));
        var reportText = File.ReadAllText(report);
        Assert.Contains("compression_guess=likely-zip", reportText);
    }

    [Fact]
    public void HelpReturnsZeroAndUnknownCommandFailsWithTwo()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        Assert.Equal(0, ConsoleApp.Run(["--help"], output, error));
        Assert.Contains("read-only, network-free Holoo discovery", output.ToString());
        Assert.Equal(string.Empty, error.ToString());

        Assert.Equal(2, ConsoleApp.Run(["bogus"], output, error));
        Assert.Contains("Unknown command: bogus", error.ToString());
    }

    [Fact]
    public void DiscoveryScannerFiltersDatabaseExtensionsAndDeduplicatesSqlInstances()
    {
        using var sandbox = new TestSandbox();
        var folder = Path.Combine(sandbox.Root, "scan");
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, "a.mdf"), [1, 2]);
        File.WriteAllBytes(Path.Combine(folder, "b.sqlite"), [3, 4]);
        File.WriteAllText(Path.Combine(folder, "notes.txt"), "ignore");

        var missingFolder = Path.Combine(sandbox.Root, "does-not-exist");
        var result = DiscoveryScanner.Scan(
            "synthetic",
            [
                new InstalledProgram("Holoo Test", folder, "1.0"),
                new InstalledProgram("Holoo Missing", missingFolder, "1.0"),
            ],
            ["HOLOO", "holoo", "SQLEXPRESS", " "]);

        Assert.Equal(2, result.CandidateDatabases.Count);
        Assert.DoesNotContain(result.CandidateDatabases, static d => d.Path.EndsWith(".txt", StringComparison.Ordinal));
        Assert.Equal(["HOLOO", "SQLEXPRESS"], result.SqlInstanceNames);
    }

    [Theory]
    [InlineData("discover")]
    [InlineData("discover --live")]
    [InlineData("discover --manager-consent-granted")]
    [InlineData("inspect --file dummy.bak --live")]
    [InlineData("inspect --file dummy.bak --manager-consent-granted")]
    public void LiveModesRejectMissingEitherConsentFlagBeforeTouchingMachine(string commandLine)
    {
        using var sandbox = new TestSandbox();
        var report = Path.Combine(sandbox.Root, "blocked.txt");
        var args = commandLine.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Concat(["--report", report])
            .ToArray();

        using var output = new StringWriter();
        using var error = new StringWriter();

        var exit = ConsoleApp.Run(args, output, error);

        Assert.Equal(2, exit);
        Assert.False(File.Exists(report));
        Assert.Contains("--live and --manager-consent-granted", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void ConsoleAppRejectsUnknownOptionAndMissingOptionValue()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        Assert.Equal(2, ConsoleApp.Run(["demo", "--sandbox"], output, error));
        Assert.Contains("requires a value", error.ToString(), StringComparison.Ordinal);

        error.GetStringBuilder().Clear();
        Assert.Equal(2, ConsoleApp.Run(["demo", "--sandbox", ".", "--bogus", "1"], output, error));
        Assert.Contains("not valid", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void SyntheticProbeRejectsSymlinkOrJunctionSandbox()
    {
        using var sandbox = new TestSandbox();
        var root = sandbox.CreateFixture();
        var link = Path.Combine(sandbox.Root, "linked-sandbox");
        try
        {
            Directory.CreateSymbolicLink(link, root);
        }
        catch (Exception ex) when (OperatingSystem.IsWindows() && (ex is UnauthorizedAccessException or IOException))
        {
            using var proc = Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = $"/c mklink /J \"{link}\" \"{root}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
            });
            proc?.WaitForExit();
            Assert.True(proc?.ExitCode == 0 && Directory.Exists(link));
        }

        try
        {
            Assert.Throws<InvalidOperationException>(() => SyntheticProbe.Discover(link));
            Assert.Throws<InvalidOperationException>(() => SyntheticProbe.BackupPath(link));
        }
        finally
        {
            if (Directory.Exists(link))
                Directory.Delete(link);
        }
    }
}
