using System.Text.Json;

namespace Kandoo.App;

public enum PairingFailureKind
{
    InvalidCode,
    Expired,
    Reused,
    HubUnavailable,
    CapabilityMissing
}

public sealed class PhonePairingException(PairingFailureKind kind, string message) : Exception(message)
{
    public PairingFailureKind Kind { get; } = kind;
}

public sealed record PhonePairingRecord(
    Guid StoreId,
    Guid DeviceId,
    string HubEndpoint,
    string StableHubIdentity,
    string SessionToken,
    string DeviceCredential,
    string? OperatorLevel);

public interface IPhonePairingStore
{
    PhonePairingRecord? Load();
    void Save(PhonePairingRecord record);
    void Clear();
}

public sealed class PhonePairingStore(string? folderPath = null) : IPhonePairingStore
{
    public const string FileName = "kandoo.phone-pairing.v1.json";
    private readonly string _path = Path.Combine(ResolveFolder(folderPath), FileName);
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    public PhonePairingRecord? Load()
    {
        try
        {
            var record = JsonSerializer.Deserialize<PhonePairingRecord>(File.ReadAllText(_path), JsonOptions);
            return record is not null && record.StoreId != Guid.Empty && record.DeviceId != Guid.Empty &&
                   !string.IsNullOrWhiteSpace(record.SessionToken) &&
                   !string.IsNullOrWhiteSpace(record.StableHubIdentity) ? record : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    public void Save(PhonePairingRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        if (record.StoreId == Guid.Empty || record.DeviceId == Guid.Empty ||
            string.IsNullOrWhiteSpace(record.SessionToken) || string.IsNullOrWhiteSpace(record.StableHubIdentity))
            throw new ArgumentException("A complete phone pairing is required.", nameof(record));
        AtomicWrite(_path, JsonSerializer.Serialize(record, JsonOptions));
    }

    public void Clear()
    {
        try { if (File.Exists(_path)) File.Delete(_path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    internal static void AtomicWrite(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, text);
        File.Move(temp, path, overwrite: true);
    }

    private static string ResolveFolder(string? path)
    {
        var folder = string.IsNullOrWhiteSpace(path)
            ? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
            : path;
        Directory.CreateDirectory(folder);
        return folder;
    }
}

public interface IPhonePairingTransport
{
    Task<PhonePairingRecord> PairAsync(string shortCode, CancellationToken cancellationToken = default);
}

public sealed class PhonePairingFlow(IPhonePairingTransport transport, IPhonePairingStore store)
{
    public async Task<PhonePairingRecord> PairAsync(string? enteredCode, CancellationToken cancellationToken = default)
    {
        var normalized = Normalize(enteredCode);
        if (normalized.Length < 8 || normalized.Any(c => !char.IsLetterOrDigit(c)))
            throw new PhonePairingException(PairingFailureKind.InvalidCode, "کد جفت‌سازی را درست وارد کنید.");

        var pairing = await transport.PairAsync(normalized, cancellationToken).ConfigureAwait(false);
        store.Save(pairing);
        return pairing;
    }

    public static string Normalize(string? code) => new((code ?? string.Empty)
        .Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());
}

public interface IDisplayCodeGrantResolver
{
    Task<PairingCode> ResolveAsync(string displayCode, CancellationToken cancellationToken = default);
}

/// <summary>The present Hub contract consumes a complete grant but does not resolve the printed short code.</summary>
public sealed class HubDisplayCodeGrantResolver : IDisplayCodeGrantResolver
{
    public Task<PairingCode> ResolveAsync(string displayCode, CancellationToken cancellationToken = default) =>
        Task.FromException<PairingCode>(new PhonePairingException(
            PairingFailureKind.CapabilityMissing,
            "اتصال با کد کوتاه ممکن نیست؛ سرویس فروشگاه هنوز امکان پیدا کردن کد جفت‌سازی را ندارد."));
}

/// <summary>Real LOCAL pairing adapter. It uses the existing consume client after grant resolution.</summary>
public sealed class LocalPhonePairingTransport(
    IDisplayCodeGrantResolver resolver,
    Func<PairingCode, HubPairingDataSource> dataSourceFactory,
    string deviceLabel = "تلفن فروشگاه") : IPhonePairingTransport
{
    public async Task<PhonePairingRecord> PairAsync(string shortCode, CancellationToken cancellationToken = default)
    {
        PairingCode grant;
        try { grant = await resolver.ResolveAsync(shortCode, cancellationToken).ConfigureAwait(false); }
        catch (PhonePairingException) { throw; }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new PhonePairingException(PairingFailureKind.HubUnavailable,
                "کامپیوتر فروشگاه در دسترس نیست. به شبکه‌ی فروشگاه وصل شوید و دوباره تلاش کنید.");
        }

        try
        {
            var paired = await dataSourceFactory(grant).PairAsync(grant, deviceLabel, cancellationToken).ConfigureAwait(false);
            return new PhonePairingRecord(paired.StoreId, paired.DeviceId, paired.HubEndpoint,
                paired.StoreId.ToString("D"), paired.SessionToken, paired.DeviceCredential, paired.OperatorLevel);
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("HTTP 410", StringComparison.Ordinal))
        {
            throw new PhonePairingException(PairingFailureKind.Expired, "مهلت این کد تمام شده است؛ کد تازه بگیرید.");
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("PAIRING_REPLAY_REJECTED", StringComparison.Ordinal))
        {
            throw new PhonePairingException(PairingFailureKind.Reused, "این کد قبلاً استفاده شده است؛ کد تازه بگیرید.");
        }
        catch (HttpRequestException)
        {
            throw new PhonePairingException(PairingFailureKind.HubUnavailable,
                "کامپیوتر فروشگاه در دسترس نیست. به شبکه‌ی فروشگاه وصل شوید و دوباره تلاش کنید.");
        }
    }
}
