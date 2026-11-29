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

    // ---- Q-REVIEW-PR60-2 finding 1: identifiers must survive redaction -------------------------

    [Theory]
    // GUID "D" — what StoreId/DeviceId/OperationId are logged as (Guid.ToString("D")).
    [InlineData("store 44444444-4444-4444-4444-444444444444 rejected the operation")]
    // GUID "N" — Guid.ToString("N"), used for temporary file names in this codebase.
    [InlineData("device 44444444444444444444444444444444 went offline")]
    // SHA-256 entry hash: 64 hex characters, the value a support agent correlates a queue with.
    [InlineData("entry_hash deadbeefdeadbeefdeadbeefdeadbeefdeadbeefdeadbeefdeadbeefdeadbeef mismatch")]
    public void Redact_keeps_identifiers_a_support_agent_needs(string text)
    {
        var redacted = OperationLogWriter.Redact(text);

        Assert.Equal(text, redacted);
        Assert.DoesNotContain("<redacted>", redacted);
    }

    [Fact]
    public void Redact_keeps_every_identifier_when_several_appear()
    {
        var text = "store 44444444-4444-4444-4444-444444444444 device 55555555-5555-5555-5555-555555555555 "
            + "hash deadbeefdeadbeefdeadbeefdeadbeefdeadbeefdeadbeefdeadbeefdeadbeef";

        var redacted = OperationLogWriter.Redact(text);

        Assert.Contains("44444444-4444-4444-4444-444444444444", redacted);
        Assert.Contains("55555555-5555-5555-5555-555555555555", redacted);
        Assert.Contains("deadbeefdeadbeefdeadbeefdeadbeefdeadbeefdeadbeefdeadbeefdeadbeef", redacted);
    }

    [Fact]
    public void Redact_still_removes_a_base64url_token_of_40_characters()
    {
        // 40 chars, base64url alphabet, contains letters outside a-f on purpose.
        const string token = "aB3dE9gH2jK5mN8pQ1rS4tU7vW0xY3zA6cD9fG2h";
        var redacted = OperationLogWriter.Redact($"token={token}");

        Assert.DoesNotContain(token, redacted);
        Assert.Contains("<redacted>", redacted);
    }

    [Fact]
    public void Redact_removes_a_jwt_and_its_identifier_shaped_payload_is_not_the_reason()
    {
        const string jwt = "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJzdWIiOiIxMjM0NTY3ODkwIn0";
        var redacted = OperationLogWriter.Redact($"Authorization: Bearer {jwt}");

        Assert.DoesNotContain("eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9", redacted);
        Assert.Contains("<redacted>", redacted);
    }

    [Theory]
    // Long identifiers and constants are not secrets and must not be silently destroyed.
    [InlineData("configuration_management_interface")]
    [InlineData("OrderCreatedSuccessfullyProcessing")]
    [InlineData("MAXIMUM_OPERATION_QUEUE_DEPTH_EXCEEDED")]
    public void Redact_does_not_swallow_prose_or_identifier_names(string text)
    {
        Assert.Equal(text, OperationLogWriter.Redact(text));
    }

    [Fact]
    public void Redact_keeps_a_guid_whose_digits_look_like_a_phone_number()
    {
        // The phone rule must not bite inside a GUID: this one has a 9-leading run of digits.
        const string guid = "00000000-0000-4000-8000-912345678901";

        Assert.Equal(guid, OperationLogWriter.Redact(guid));
    }

    [Fact]
    public void Redact_is_idempotent_so_FormatLine_can_run_it_again()
    {
        var once = OperationLogWriter.Redact(
            "phone 09123456789 token aB3dE9gH2jK5mN8pQ1rS4tU7vW0xY3zA6cD9fG2h "
            + "store 44444444-4444-4444-4444-444444444444");

        Assert.Equal(once, OperationLogWriter.Redact(once));
        Assert.Contains("44444444-4444-4444-4444-444444444444", once);
    }

    // ---- Q-REVIEW-PR60-2 note 2: the comment promised separators, the pattern did not --------

    [Theory]
    [InlineData("phone 0912-345-6789 called")]
    [InlineData("phone 0912 345 6789 called")]
    [InlineData("phone +98 912 345 6789 called")]
    [InlineData("phone 00989123456789 called")]
    [InlineData("phone 09123456789 called")]
    [InlineData("phone ۰۹۱۲۳۴۵۶۷۸۹ called")]
    [InlineData("phone ۰۹۱۲-۳۴۵-۶۷۸۹ called")]
    [InlineData("phone (0912) 345 6789 called")]
    [InlineData("phone (0912)3456789 called")]
    [InlineData("phone (+98) 912 345 6789 called")]
    [InlineData("phone 989123456789 called")]
    public void Redact_removes_phone_numbers_however_they_are_written(string text)
    {
        var redacted = OperationLogWriter.Redact(text);

        Assert.Contains("<phone>", redacted);
        Assert.DoesNotContain("912", redacted);
    }

    [Theory]
    // A digit run next to a currency word is a price. Redacting it would make a shop's
    // diagnostic report useless while hiding nothing about a person.
    [InlineData("مبلغ ۹۱۲ ۳۴۵ ۶۷۸۹ ریال")]
    [InlineData("amount 912 345 6789 Rials")]
    [InlineData("total 912 345 6789 Tomans")]
    public void Redact_does_not_touch_an_amount(string text)
    {
        Assert.Equal(text, OperationLogWriter.Redact(text));
    }

    [Fact]
    public void A_phone_does_not_eat_an_adjacent_identifier()
    {
        // The lookbehind/lookahead guards must stop the phone rule from matching inside a hex run.
        const string text = "a09123456789b";

        Assert.Equal(text, OperationLogWriter.Redact(text));
    }

    // ---- Q-REVIEW-PR60-2 note 3: FormatLine redacts, so no caller can leak by forgetting -------

    [Fact]
    public void FormatLine_redacts_a_message_that_reaches_it_unredacted()
    {
        var line = OperationLogWriter.FormatLine(
            FixedNow, "ERROR", "Sync", "token=aB3dE9gH2jK5mN8pQ1rS4tU7vW0xY3zA6cD9fG2h", null);

        Assert.DoesNotContain("aB3dE9gH2jK5mN8pQ1rS4tU7vW0xY3zA6cD9fG2h", line);
        Assert.Contains("<redacted>", line);
    }

    [Fact]
    public void FormatLine_redacts_an_exception_message_that_embeds_a_phone_number()
    {
        var line = OperationLogWriter.FormatLine(
            FixedNow, "ERROR", "Sms", "delivery failed",
            new InvalidOperationException("no route to 0912-345-6789"));

        Assert.Contains("<phone>", line);
        Assert.DoesNotContain("0912-345-6789", line);
    }

    [Fact]
    public void FormatLine_keeps_an_identifier_in_the_message()
    {
        var line = OperationLogWriter.FormatLine(
            FixedNow, "INFO", "Hub", "store 44444444-4444-4444-4444-444444444444 started", null);

        Assert.Contains("44444444-4444-4444-4444-444444444444", line);
    }

    [Fact]
    public void Write_stores_the_redacted_form_even_when_the_caller_forgets()
    {
        var writer = NewWriter();

        writer.Write("ERROR", "Sync", "token=aB3dE9gH2jK5mN8pQ1rS4tU7vW0xY3zA6cD9fG2h "
            + "store 44444444-4444-4444-4444-444444444444");

        var content = File.ReadAllText(writer.CurrentFilePath);
        Assert.DoesNotContain("aB3dE9gH2jK5mN8pQ1rS4tU7vW0xY3zA6cD9fG2h", content);
        Assert.Contains("44444444-4444-4444-4444-444444444444", content);
    }
}
