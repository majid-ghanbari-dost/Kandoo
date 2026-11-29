using Kandoo.Core;
using Xunit;

namespace Kandoo.Core.Tests;

/// <summary>
/// C-PLAT item 5 — the log folder. These tests use a temporary directory and never touch a
/// real user profile; no synthetic content here is presented as a real scan or real data.
/// </summary>
public sealed class OperationLogWriterTests : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(),
        "kandoo-log-" + Guid.NewGuid().ToString("N"));

    private static readonly DateTimeOffset FixedNow =
        new(2026, 11, 29, 8, 2, 11, TimeSpan.Zero);

    private OperationLogWriter NewWriter(DateTimeOffset? now = null, int retainedDays = 14) =>
        new(_directory, () => now ?? FixedNow, retainedDays);

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, true);
            }
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void Write_creates_the_folder_and_a_daily_file()
    {
        var writer = NewWriter();

        Assert.True(writer.Write("INFO", "Hub", "started"));
        Assert.True(File.Exists(Path.Combine(_directory, "kandoo-2026-11-29.log")));
    }

    [Fact]
    public void Write_pins_the_line_format()
    {
        var writer = NewWriter();
        writer.Write("ERROR", "Invoices", "publish failed", new InvalidOperationException("boom"));

        var line = File.ReadAllLines(writer.CurrentFilePath).Single();

        Assert.Equal("2026-11-29T08:02:11Z ERROR Invoices publish failed :: InvalidOperationException: boom", line);
    }

    [Fact]
    public void Write_appends_rather_than_overwrites()
    {
        var writer = NewWriter();
        writer.Write("INFO", "Hub", "one");
        writer.Write("INFO", "Hub", "two");

        Assert.Equal(2, File.ReadAllLines(writer.CurrentFilePath).Length);
    }

    [Fact]
    public void Write_keeps_one_event_on_one_line()
    {
        var writer = NewWriter();
        writer.Write("ERROR", "Sync", "line one\r\nline two\nline three");

        var lines = File.ReadAllLines(writer.CurrentFilePath);

        Assert.Single(lines);
        Assert.Contains("line one line two line three", lines[0]);
    }

    [Fact]
    public void A_crafted_message_cannot_forge_a_second_entry()
    {
        var writer = NewWriter();
        writer.Write("INFO", "Sync", "ok\n2026-01-01T00:00:00Z ERROR Fake forged");

        Assert.Single(File.ReadAllLines(writer.CurrentFilePath));
    }

    [Fact]
    public void FileNameFor_uses_utc_dates()
    {
        // 23:30 in Tehran is 20:00 UTC the same day; a UTC+14 local time would roll the date.
        var timestamp = new DateTimeOffset(2026, 11, 29, 23, 30, 0, TimeSpan.FromHours(3.5));

        var name = OperationLogWriter.FileNameFor(timestamp);

        Assert.Equal("kandoo-2026-11-29.log", name);
    }

    [Fact]
    public void Old_files_are_pruned_so_the_folder_cannot_grow_without_bound()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(Path.Combine(_directory, "kandoo-2026-11-20.log"), "old\n");
        File.WriteAllText(Path.Combine(_directory, "kandoo-2026-11-28.log"), "recent\n");
        File.WriteAllText(Path.Combine(_directory, "notes.txt"), "not ours\n");

        var writer = NewWriter(retainedDays: 3);
        writer.Write("INFO", "Hub", "today");

        Assert.False(File.Exists(Path.Combine(_directory, "kandoo-2026-11-20.log")));
        Assert.True(File.Exists(Path.Combine(_directory, "kandoo-2026-11-28.log")));
        // Files we did not create are never touched.
        Assert.True(File.Exists(Path.Combine(_directory, "notes.txt")));
    }

    [Fact]
    public void Write_never_throws_when_the_folder_is_unusable()
    {
        // A file where the directory should be makes creation fail on every platform.
        Directory.CreateDirectory(Path.GetDirectoryName(_directory)!);
        File.WriteAllText(_directory, "not a directory");
        var writer = new OperationLogWriter(_directory, () => FixedNow);

        var written = writer.Write("INFO", "Hub", "this cannot land");

        Assert.False(written);
    }

    [Fact]
    public void The_log_folder_sits_under_the_kandoo_data_root()
    {
        // Guards the wiring mistake caught while building this: the app must pass the resolved
        // data ROOT and let the writer append "logs", never a backup or capture folder.
        var root = Path.Combine(Path.GetTempPath(), "kandoo-root-" + Guid.NewGuid().ToString("N"));
        var paths = KandooDataPaths.Resolve(root, Path.Combine(Path.GetTempPath(), "kandoo-install-" + Guid.NewGuid().ToString("N")));

        var writer = new OperationLogWriter(paths.LogsDirectory, () => FixedNow);
        writer.Write("INFO", "Hub", "started");

        Assert.Equal(Path.Combine(root, "logs"), writer.Directory);
        Assert.True(File.Exists(Path.Combine(root, "logs", "kandoo-2026-11-29.log")));
        try
        {
            Directory.Delete(root, true);
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void Write_rejects_an_empty_level_or_component()
    {
        var writer = NewWriter();

        Assert.False(writer.Write("", "Hub", "message"));
        Assert.False(writer.Write("INFO", " ", "message"));
    }

    [Fact]
    public void Constructor_rejects_an_empty_directory()
    {
        Assert.Throws<ArgumentException>(() => new OperationLogWriter(" "));
    }

    [Fact]
    public void RetainedDays_must_keep_at_least_one_day()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => NewWriter(retainedDays: 0));
    }

    [Fact]
    public void Redact_removes_tokens_and_phone_numbers()
    {
        var text = "token=eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9abcdef phone=09123456789";

        var redacted = OperationLogWriter.Redact(text);

        Assert.DoesNotContain("eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9abcdef", redacted);
        Assert.DoesNotContain("09123456789", redacted);
        Assert.Contains("<redacted>", redacted);
        Assert.Contains("<phone>", redacted);
    }

    [Fact]
    public void Redact_leaves_ordinary_text_alone()
    {
        var text = "Hub started on port 8787";

        Assert.Equal(text, OperationLogWriter.Redact(text));
    }
}
