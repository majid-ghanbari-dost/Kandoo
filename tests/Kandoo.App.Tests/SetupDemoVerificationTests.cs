using System.Text.RegularExpressions;
using Kandoo.App;
using Xunit;

namespace Kandoo.App.Tests;

// All phone numbers in these tests are fictional.
public sealed class SetupDemoVerificationTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "kandoo-setup-test-" + Guid.NewGuid());
    private readonly TestClock _clock = new();

    [Fact]
    public void OutboxContainsDemoCode_CodeCanOnlyBeUsedOnce()
    {
        var verification = new SetupDemoVerification(_directory, _clock);
        verification.Send("۰۹۱۲۳۴۵۶۷۸۹");
        var line = File.ReadAllText(Path.Combine(_directory, "demo-sms.log"));
        Assert.Contains("+989123456789", line);
        Assert.Contains("نمایشی", line);
        var code = Regex.Match(line, @"\d{6}(?=\s*$)").Value;
        Assert.Equal(6, code.Length);
        Assert.True(verification.Verify(code));
        Assert.False(verification.Verify(code));
    }

    [Fact]
    public void ExpirationAndAttemptLimitRequireNewCode()
    {
        var verification = new SetupDemoVerification(_directory, _clock);
        verification.Send("09123456789");
        var code = ReadCode();
        _clock.Now = _clock.Now.AddMinutes(5);
        Assert.False(verification.Verify(code));
        verification.Send("09123456789");
        code = ReadCode();
        var wrong = code == "000000" ? "111111" : "000000";
        for (var i = 0; i < 5; i++) Assert.False(verification.Verify(wrong));
        Assert.False(verification.Verify(code));
        verification.Send("09123456789");
        Assert.True(verification.Verify(ReadCode()));
    }

    [Fact]
    public void PersianDigitsAreAcceptedAndFailedWritesInvalidateOldCode()
    {
        var verification = new SetupDemoVerification(_directory, _clock);
        verification.Send("09123456789");
        var code = ReadCode();
        var persianCode = string.Concat(code.Select(c => (char)('۰' + c - '0')));
        Assert.True(verification.Verify(persianCode));
        verification.Send("09123456789");
        code = ReadCode();
        File.Delete(Path.Combine(_directory, "demo-sms.log"));
        Directory.Delete(_directory);
        File.WriteAllText(_directory, "not a directory");
        try
        {
            Assert.ThrowsAny<IOException>(() => verification.Send("09123456789"));
            Assert.False(verification.Verify(code));
        }
        finally { File.Delete(_directory); }
    }

    [Fact]
    public void InvalidNumberCannotProduceCode()
    {
        var verification = new SetupDemoVerification(_directory, _clock);
        Assert.Throws<ArgumentException>(() => verification.Send("not a phone"));
        Assert.False(verification.Verify("000000"));
        Assert.False(Directory.Exists(_directory));
    }

    private string ReadCode() => Regex.Match(File.ReadAllLines(Path.Combine(_directory, "demo-sms.log"))[^1], @"\d{6}$").Value;
    public void Dispose() { if (Directory.Exists(_directory)) Directory.Delete(_directory, true); }

    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
