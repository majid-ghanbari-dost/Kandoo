using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Kandoo.App;

/// <summary>
/// Local-only demonstration of manager-number verification. This does not send an
/// SMS or prove control of a phone number; the code is written to the demo outbox.
/// </summary>
public sealed class SetupDemoVerification
{
    private const int MaxAttempts = 5;
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);
    private readonly string _outboxDirectory;
    private readonly TimeProvider _time;
    private string? _code;
    private DateTimeOffset _expiresAt;
    private int _attempts;

    public SetupDemoVerification(string outboxDirectory, TimeProvider? timeProvider = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outboxDirectory);
        _outboxDirectory = outboxDirectory;
        _time = timeProvider ?? TimeProvider.System;
    }

    /// <summary>Exposes the outstanding demo code so the UI can show it on screen (UI-QUALITY-SPEC §3).</summary>
    public string? CurrentDemoCode => _code;

    /// <summary>Creates a fresh code and appends it to demo-sms.log, or throws if the outbox is unavailable.</summary>
    public void Send(string phone)
    {
        if (!CustomerPhone.TryNormalize(phone, out var normalized))
            throw new ArgumentException("شماره موبایل معتبر نیست.", nameof(phone));

        // Invalidate the previous code even if writing the new one fails.
        _code = null;
        _attempts = 0;
        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
        var now = _time.GetUtcNow();
        Directory.CreateDirectory(_outboxDirectory);
        var line = $"{now:O}\t{normalized}\tکد تأیید نمایشی کندو: {code}";
        File.AppendAllText(Path.Combine(_outboxDirectory, "demo-sms.log"), line + Environment.NewLine, Encoding.UTF8);
        _code = code;
        _expiresAt = now.Add(Lifetime);
    }

    /// <summary>Consumes a valid code once. Codes expire after five minutes or five failed attempts.</summary>
    public bool Verify(string? input)
    {
        if (_code is null || _time.GetUtcNow() >= _expiresAt || _attempts >= MaxAttempts)
        {
            _code = null;
            return false;
        }

        // Accept Persian and Arabic-Indic digits without accepting arbitrary punctuation.
        var value = input?.Trim();
        if (value is not null)
        {
            var chars = value.ToCharArray();
            for (var i = 0; i < chars.Length; i++)
            {
                if (chars[i] is >= '\u06F0' and <= '\u06F9') chars[i] = (char)('0' + chars[i] - '\u06F0');
                else if (chars[i] is >= '\u0660' and <= '\u0669') chars[i] = (char)('0' + chars[i] - '\u0660');
            }
            value = new string(chars);
        }

        if (!string.Equals(value, _code, StringComparison.Ordinal))
        {
            _attempts++;
            return false;
        }

        _code = null;
        return true;
    }
}
