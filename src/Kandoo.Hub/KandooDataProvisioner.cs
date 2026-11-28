using Kandoo.Core;

namespace Kandoo.Hub;

/// <summary>
/// First-run provisioning of the data folder, invoked by the installed launcher as
/// <c>Kandoo.Hub.exe --provision-data &lt;dataRoot&gt; &lt;installDirectory&gt;</c>.
/// </summary>
/// <remarks>
/// This lives inside the Hub binary on purpose. The installer, the launcher and the app all need
/// the same answer to "where does the data live and is that allowed", and the Hub is the one
/// component that already links <see cref="KandooDataPaths"/>; putting the rule in PowerShell would
/// create a second copy that silently drifts from the first.
///
/// Nothing here deletes anything. An upgrade calls this against a folder that already holds a
/// database, so every operation is create-if-missing and the report says what it found.
/// </remarks>
public static class KandooDataProvisioner
{
    public const string Argument = "--provision-data";

    /// <summary>True when the process should provision instead of starting the web host.</summary>
    public static bool IsProvisioningRequest(string[] args) =>
        args.Length > 0 && string.Equals(args[0], Argument, StringComparison.Ordinal);

    /// <summary>
    /// Provisions and returns the process exit code: 0 on success, 2 for a refused data folder
    /// (the Setup wizard's message), 1 for anything else.
    /// </summary>
    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        if (args.Length < 2 || string.IsNullOrWhiteSpace(args[1]))
        {
            error.WriteLine("PROVISION_FAILED a data directory is required.");
            error.WriteLine("usage: Kandoo.Hub.exe " + Argument + " <dataDirectory> <installDirectory>");
            return 1;
        }

        var requested = args[1];
        var install = args.Length > 2 && !string.IsNullOrWhiteSpace(args[2])
            ? args[2]
            : AppContext.BaseDirectory;

        try
        {
            var paths = KandooDataPaths.Resolve(requested, install);
            var created = paths.EnsureCreated();
            var probe = paths.Probe();

            foreach (var folder in created)
            {
                output.WriteLine("PROVISION_CREATED " + folder);
            }

            output.WriteLine("PROVISION_ROOT " + paths.Root);
            output.WriteLine("PROVISION_DATABASE " + paths.DatabasePath);
            output.WriteLine("PROVISION_OUTCOME " + (probe.IsFirstRun ? "FIRST_RUN" : "EXISTING_DATA"));
            output.WriteLine("PROVISION_DATABASE_PRESENT " + probe.DatabaseExists);
            output.WriteLine("PROVISION_DATABASE_BYTES " + probe.DatabaseBytes);
            output.WriteLine("PROVISION_BACKUPS " + probe.BackupCount);

            WriteFirstRunNote(paths, probe, output);
            return 0;
        }
        catch (ArgumentException exception)
        {
            // A refused data folder is an expected, explainable outcome: the wizard shows this text.
            error.WriteLine("PROVISION_REFUSED " + exception.Message);
            return 2;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            error.WriteLine("PROVISION_FAILED " + exception.GetType().Name + ": " + exception.Message);
            return 1;
        }
    }

    private static void WriteFirstRunNote(KandooDataPaths paths, KandooDataProbe probe, TextWriter output)
    {
        // Rewritten on every provision so it always describes the current folders; an upgrade that
        // moves the data folder therefore corrects a stale note instead of leaving a wrong path.
        try
        {
            var lines = new List<string>
            {
                "KANDOO — data folder",
                "====================",
                string.Empty,
                "Data folder : " + paths.Root,
                "Database    : " + paths.DatabasePath,
                "Backups     : " + paths.BackupsDirectory,
                "Logs        : " + paths.LogsDirectory,
                "Captures    : " + paths.CapturesDirectory,
                string.Empty,
                probe.IsFirstRun
                    ? "This is a first run: no database existed in this folder yet."
                    : $"Existing data was kept ({probe.DatabaseBytes} bytes, {probe.BackupCount} backup(s)).",
                string.Empty,
                "Notes",
                "-----",
                "- This folder is NOT inside Program Files. Uninstalling Kandoo removes the program",
                "  files and leaves this folder, so your invoices survive a reinstall.",
                "- Backups in the backups folder protect against a damaged database, not against a",
                "  failed disk or a lost PC. Copy this folder to another disk occasionally.",
                "- To move the data, copy this whole folder to the new location and run the installer",
                "  again, choosing that folder on the data step.",
                string.Empty,
                "Generated " + DateTimeOffset.UtcNow.ToString("O")
            };

            File.WriteAllLines(paths.RunbookPath, lines);
            output.WriteLine("PROVISION_NOTE " + paths.RunbookPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A read-only data folder that still holds a usable database must not stop the Hub.
            output.WriteLine("PROVISION_NOTE_UNAVAILABLE " + exception.GetType().Name);
        }
    }
}
