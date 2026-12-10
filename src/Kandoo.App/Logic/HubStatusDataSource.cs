using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Kandoo.Core;

namespace Kandoo.App;

/// <summary>Data source for Hub operational status (<c>/status/v0</c>), replication chip (<c>/replication/v0</c>), and period stats (<c>/stats/v0</c>).</summary>
public sealed class HubStatusDataSource
{
    public const string ManualDownloadReleaseUrl = "https://github.com/majid-ghanbari-dost/Kandoo/releases/tag/main-latest";

    private readonly HttpClient _client;
    private readonly HubConnectionSettings _settings;
    private readonly string _baseUrl;

    public HubStatusDataSource(HttpClient client, HubConnectionSettings settings)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _baseUrl = HubApiUtilities.ValidatedBaseUrl(settings);
    }

    public async Task<HubStatusRow> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get, $"{_baseUrl}/v1/stores/{_settings.StoreId:D}/status/v0");
        HubApiUtilities.Authorize(request, _settings);
        using var response = await _client.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Hub status request failed with HTTP {(int)response.StatusCode}.");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        return StatusMapper.Map(document.RootElement);
    }

    public async Task<HubStatsRow> GetStatsAsync(CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get, $"{_baseUrl}/v1/stores/{_settings.StoreId:D}/stats/v0");
        HubApiUtilities.Authorize(request, _settings);
        using var response = await _client.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Hub stats request failed with HTTP {(int)response.StatusCode}.");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        return StatsMapper.Map(document.RootElement);
    }

    public async Task<HubReplicationStatusRow?> TryGetReplicationAsync(CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get, $"{_baseUrl}/v1/stores/{_settings.StoreId:D}/replication/v0");
        HubApiUtilities.Authorize(request, _settings);
        using var response = await _client.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Hub replication status request failed with HTTP {(int)response.StatusCode}.");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        return ReplicationMapper.Map(document.RootElement);
    }

    public static string BuildBackupFileName(DateTimeOffset utcNow, Guid? backupId = null) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"kandoo-hub-{utcNow.ToUniversalTime():yyyyMMddTHHmmssZ}-{(backupId ?? Guid.NewGuid()):N}.db");
}

/// <summary>
/// Safe local SQLite file snapshot and offline restore helpers for <c>SettingsPage</c>:
/// verifies the 16-byte SQLite 3 magic header before accepting a backup or restore source,
/// copies with <see cref="FileShare.ReadWrite"/> via atomic temporary files, snapshots non-empty
/// <c>-wal</c> journals alongside backups, checks exclusive destination access before restore,
/// and removes stale <c>-wal</c>/<c>-shm</c> sidecars so old WAL frames cannot corrupt a restored DB.
/// </summary>
public static class HubLocalBackupOperations
{
    public const int MinimumSqliteFileBytes = 100;
    private static readonly byte[] Sqlite3HeaderBytes = Encoding.ASCII.GetBytes("SQLite format 3\0");

    public static void ValidateSqliteBackupFile(string backupFilePath)
    {
        if (string.IsNullOrWhiteSpace(backupFilePath) || !File.Exists(backupFilePath))
        {
            throw new FileNotFoundException("فایل پایگاه دادهٔ پشتیبان یافت نشد.", backupFilePath);
        }

        using var stream = new FileStream(
            backupFilePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete);

        if (stream.Length < MinimumSqliteFileBytes)
        {
            throw new InvalidDataException("فایل پشتیبان معتبر نیست (اندازهٔ فایل کمتر از سرآیند استاندارد SQLite است).");
        }

        Span<byte> header = stackalloc byte[Sqlite3HeaderBytes.Length];
        var read = stream.ReadAtLeast(header, Sqlite3HeaderBytes.Length, throwOnEndOfStream: false);
        if (read < Sqlite3HeaderBytes.Length || !header.SequenceEqual(Sqlite3HeaderBytes))
        {
            throw new InvalidDataException("فایل انتخاب‌شده یک پایگاه دادهٔ معتبر SQLite 3 نیست.");
        }
    }

    public static string CreateSharedSnapshotCopy(string sourceDbPath, string destinationBackupPath)
    {
        ValidateSqliteBackupFile(sourceDbPath);
        var destinationDir = Path.GetDirectoryName(Path.GetFullPath(destinationBackupPath));
        if (!string.IsNullOrWhiteSpace(destinationDir))
        {
            Directory.CreateDirectory(destinationDir);
        }

        CopySharedFileAtomically(sourceDbPath, destinationBackupPath);
        ValidateSqliteBackupFile(destinationBackupPath);

        var sourceWalPath = sourceDbPath + "-wal";
        var destWalPath = destinationBackupPath + "-wal";
        if (File.Exists(sourceWalPath) && new FileInfo(sourceWalPath).Length > 0)
        {
            CopySharedFileAtomically(sourceWalPath, destWalPath);
        }
        else if (File.Exists(destWalPath))
        {
            File.Delete(destWalPath);
        }

        return destinationBackupPath;
    }

    public static void EnsureDestinationDatabaseNotInUse(string destinationDbPath)
    {
        if (!File.Exists(destinationDbPath))
        {
            return;
        }

        try
        {
            using var dbLockProbe = new FileStream(
                destinationDbPath,
                FileMode.Open,
                FileAccess.ReadWrite,
                FileShare.None);

            var walPath = destinationDbPath + "-wal";
            if (File.Exists(walPath))
            {
                using var walLockProbe = new FileStream(
                    walPath,
                    FileMode.Open,
                    FileAccess.ReadWrite,
                    FileShare.None);
            }
        }
        catch (IOException exception)
        {
            throw new IOException(
                "پایگاه دادهٔ هاب در حال استفاده توسط سرویس فعال هاب است؛ لطفاً ابتدا سرویس Kandoo Hub را متوقف کنید و دوباره بازیابی را بزنید.",
                exception);
        }
    }

    public static void RestoreValidatedBackupToDatabase(string validatedBackupPath, string destinationDbPath)
    {
        ValidateSqliteBackupFile(validatedBackupPath);
        EnsureDestinationDatabaseNotInUse(destinationDbPath);

        CopySharedFileAtomically(validatedBackupPath, destinationDbPath);

        var backupWalPath = validatedBackupPath + "-wal";
        var destWalPath = destinationDbPath + "-wal";
        var destShmPath = destinationDbPath + "-shm";

        if (File.Exists(destShmPath))
        {
            File.Delete(destShmPath);
        }

        if (File.Exists(backupWalPath) && new FileInfo(backupWalPath).Length > 0)
        {
            CopySharedFileAtomically(backupWalPath, destWalPath);
        }
        else if (File.Exists(destWalPath))
        {
            File.Delete(destWalPath);
        }
    }

    private static void CopySharedFileAtomically(string sourcePath, string destinationPath)
    {
        var tempPath = $"{destinationPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var source = new FileStream(
                       sourcePath,
                       FileMode.Open,
                       FileAccess.Read,
                       FileShare.ReadWrite | FileShare.Delete))
            using (var destination = new FileStream(
                       tempPath,
                       FileMode.CreateNew,
                       FileAccess.Write,
                       FileShare.None))
            {
                source.CopyTo(destination);
                destination.Flush(flushToDisk: true);
            }

            File.Move(tempPath, destinationPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }
}

/// <summary>Hub status snapshot mapped from <c>GET /v1/stores/{id}/status/v0</c>.</summary>
public sealed record HubStatusRow(
    string Status,
    string? SmsConfiguration,
    string? BackupStatus,
    string? LastSync,
    string? VersionValue = null,
    string? VersionReason = null,
    DateTimeOffset? LastSyncAtUtc = null,
    string? LastSyncReason = null,
    DateTimeOffset? LastBackupAtUtc = null,
    string? LastBackupReason = null,
    long? FreeDiskBytes = null,
    string? FreeDiskReason = null,
    bool? SmsEnabled = null,
    string? SmsReason = null)
{
    public string VersionDisplay =>
        !string.IsNullOrWhiteSpace(VersionValue)
            ? VersionValue!
            : TranslateReason(VersionReason, "نامشخص");

    public string LastSyncDisplay =>
        LastSyncAtUtc is DateTimeOffset syncAt
            ? FormatPersianTimestamp(syncAt)
            : !string.IsNullOrWhiteSpace(LastSync)
                ? LastSync!
                : TranslateReason(LastSyncReason, "هنوز هماهنگی ثبت نشده");

    public string LastBackupDisplay =>
        LastBackupAtUtc is DateTimeOffset backupAt
            ? FormatPersianTimestamp(backupAt)
            : !string.IsNullOrWhiteSpace(BackupStatus)
                ? BackupStatus!
                : TranslateReason(LastBackupReason, "پشتیبان یافت نشد");

    public string FreeDiskDisplay =>
        FreeDiskBytes is long bytes && bytes >= 0
            ? FormatDiskBytes(bytes)
            : TranslateReason(FreeDiskReason, "نامشخص");

    public string SmsDisplay =>
        SmsEnabled is bool enabled
            ? (enabled ? "روشن" : "خاموش")
            : !string.IsNullOrWhiteSpace(SmsConfiguration)
                ? SmsConfiguration!
                : TranslateReason(SmsReason, "خاموش");

    public static string FormatDiskBytes(long bytes)
    {
        const double oneGb = 1024d * 1024d * 1024d;
        const double oneMb = 1024d * 1024d;
        if (bytes >= oneGb)
        {
            return FormattableString.Invariant($"{bytes / oneGb:0.0} گیگابایت");
        }

        if (bytes >= oneMb)
        {
            return FormattableString.Invariant($"{bytes / oneMb:0} مگابایت");
        }

        return FormattableString.Invariant($"{bytes:N0} بایت");
    }

    public static string FormatPersianTimestamp(DateTimeOffset timestampUtc)
    {
        var tehran = JalaliDateConverter.ToTehran(timestampUtc);
        var dateText = JalaliDateConverter.Format(timestampUtc);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{dateText} ساعت {tehran.Hour:00}:{tehran.Minute:00}");
    }

    private static string TranslateReason(string? reason, string fallback) => reason switch
    {
        "NO_ACKNOWLEDGED_SYNC" => "هنوز هماهنگی ثبت نشده",
        "BACKUP_DISABLED" => "پشتیبان‌گیری غیرفعال",
        "NO_BACKUP_FOUND" => "هنوز پشتیبانی ساخته نشده",
        "BACKUP_STATUS_UNAVAILABLE" => "وضعیت پشتیبان در دسترس نیست",
        "DISK_SPACE_UNAVAILABLE" => "فضای دیسک در دسترس نیست",
        "SMS_CONFIG_INVALID" => "پیکربندی نامعتبر",
        "VERSION_UNAVAILABLE" => "نسخه نامشخص",
        _ => fallback
    };
}

/// <summary>Hub today stats row mapped from <c>GET /v1/stores/{id}/stats/v0</c>.</summary>
public sealed record HubStatsRow(
    long InvoiceCount,
    long SalesRials)
{
    public string SalesDisplay => FormattableString.Invariant($"{SalesRials:N0} ریال");
}

public static class StatusMapper
{
    public static HubStatusRow Map(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("Hub status response must be a JSON object.");
        }

        var status = RequiredString(root, "status");

        string? versionVal = null;
        string? versionReason = null;
        if (root.TryGetProperty("version", out var verObj) && verObj.ValueKind == JsonValueKind.Object)
        {
            versionVal = OptionalString(verObj, "value") ?? OptionalString(verObj, "hub_version");
            versionReason = OptionalString(verObj, "reason");
        }

        DateTimeOffset? lastSyncUtc = null;
        string? lastSyncReason = null;
        string? legacyLastSync = null;
        if (root.TryGetProperty("last_sync", out var syncEl))
        {
            if (syncEl.ValueKind == JsonValueKind.Object)
            {
                lastSyncUtc = OptionalTimestamp(syncEl, "at_utc");
                lastSyncReason = OptionalString(syncEl, "reason");
            }
            else if (syncEl.ValueKind == JsonValueKind.String)
            {
                legacyLastSync = syncEl.GetString();
            }
        }

        DateTimeOffset? lastBackupUtc = null;
        string? lastBackupReason = null;
        if (root.TryGetProperty("last_backup", out var backupEl) && backupEl.ValueKind == JsonValueKind.Object)
        {
            lastBackupUtc = OptionalTimestamp(backupEl, "at_utc");
            lastBackupReason = OptionalString(backupEl, "reason");
        }

        long? freeDiskBytes = null;
        string? freeDiskReason = null;
        if (root.TryGetProperty("free_disk", out var diskEl) && diskEl.ValueKind == JsonValueKind.Object)
        {
            if (diskEl.TryGetProperty("bytes", out var bytesEl) &&
                bytesEl.ValueKind == JsonValueKind.Number &&
                bytesEl.TryGetInt64(out var parsedBytes))
            {
                freeDiskBytes = parsedBytes;
            }

            freeDiskReason = OptionalString(diskEl, "reason");
        }

        bool? smsEnabled = null;
        string? smsReason = null;
        if (root.TryGetProperty("sms", out var smsEl) && smsEl.ValueKind == JsonValueKind.Object)
        {
            if (smsEl.TryGetProperty("enabled", out var enEl) &&
                (enEl.ValueKind == JsonValueKind.True || enEl.ValueKind == JsonValueKind.False))
            {
                smsEnabled = enEl.GetBoolean();
            }

            smsReason = OptionalString(smsEl, "reason");
        }

        var smsSummary = smsEnabled is bool en ? (en ? "روشن" : "خاموش") : OptionalString(root, "sms_configuration");
        var backupSummary = OptionalString(root, "backup_status");

        return new HubStatusRow(
            Status: status,
            SmsConfiguration: smsSummary,
            BackupStatus: backupSummary,
            LastSync: legacyLastSync,
            VersionValue: versionVal,
            VersionReason: versionReason,
            LastSyncAtUtc: lastSyncUtc,
            LastSyncReason: lastSyncReason,
            LastBackupAtUtc: lastBackupUtc,
            LastBackupReason: lastBackupReason,
            FreeDiskBytes: freeDiskBytes,
            FreeDiskReason: freeDiskReason,
            SmsEnabled: smsEnabled,
            SmsReason: smsReason);
    }

    private static string RequiredString(JsonElement parent, string name)
    {
        var value = OptionalString(parent, name);
        return value ?? throw new JsonException($"Status field {name} must be a non-empty string.");
    }

    private static string? OptionalString(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
            return null;
        if (value.ValueKind != JsonValueKind.String)
            return null;
        var text = value.GetString();
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    private static DateTimeOffset? OptionalTimestamp(JsonElement parent, string name)
    {
        var raw = OptionalString(parent, name);
        return raw is not null && DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dto)
            ? dto
            : null;
    }
}

public static class StatsMapper
{
    public static HubStatsRow Map(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Object &&
            root.TryGetProperty("periods", out var periods) &&
            periods.ValueKind == JsonValueKind.Object &&
            periods.TryGetProperty("today", out var today) &&
            today.ValueKind == JsonValueKind.Object)
        {
            return new HubStatsRow(
                RequiredInt64(today, "invoice_count"),
                RequiredInt64(today, "sales_rials"));
        }

        return new HubStatsRow(
            RequiredInt64(root, "invoice_count"),
            RequiredInt64(root, "sales_rials"));
    }

    private static long RequiredInt64(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Number ||
            !value.TryGetInt64(out var result) || result < 0)
        {
            throw new JsonException($"Stats field {name} must be a non-negative integer.");
        }

        return result;
    }
}

/// <summary>Replication outbox &amp; sync chip snapshot mapped from <c>GET /v1/stores/{id}/replication/v0</c>.</summary>
public sealed record HubReplicationStatusRow(
    string Status,
    string Chip,
    long OutboxDepth,
    long ConsecutiveFailures = 0,
    bool WriterFenced = false,
    DateTimeOffset? LastAttemptAtUtc = null,
    DateTimeOffset? LastSuccessAtUtc = null,
    DateTimeOffset? NextAttemptAtUtc = null,
    string? LastStatus = null,
    string? LastReason = null)
{
    public string ChipBadgeText => WriterFenced
        ? "قفل نوشتن فعال"
        : Chip switch
        {
            "SYNCED" => "همگام با ابر",
            "PENDING" => FormattableString.Invariant($"در صف ارسال ({OutboxDepth:N0})"),
            "OFFLINE" => FormattableString.Invariant($"آفلاین · در صف ({OutboxDepth:N0})"),
            "IDLE" => "آماده (صف خالی)",
            "NEVER_RUN" => "محلی (اجرانشده)",
            _ => "نامشخص"
        };

    public string ChipBadgeHex => WriterFenced || string.Equals(Chip, "OFFLINE", StringComparison.Ordinal)
        ? "#9A3B0A"
        : string.Equals(Chip, "SYNCED", StringComparison.Ordinal)
            ? "#256B43"
            : string.Equals(Chip, "PENDING", StringComparison.Ordinal)
                ? "#6B5A3E"
                : "#5A4630";

    public string QueueDetailDisplay
    {
        get
        {
            if (WriterFenced)
            {
                return "حصار نویسنده (Writer Fence) فعال است؛ ارسال متوقف شده است.";
            }

            if (string.Equals(Chip, "OFFLINE", StringComparison.Ordinal))
            {
                var parts = new List<string>
                {
                    FormattableString.Invariant($"{OutboxDepth:N0} رویداد در صف"),
                    FormattableString.Invariant($"{ConsecutiveFailures:N0} تلاش ناموفق")
                };
                if (!string.IsNullOrWhiteSpace(LastReason))
                {
                    parts.Add($"علت: {LastReason}");
                }

                if (NextAttemptAtUtc is DateTimeOffset nextAt)
                {
                    parts.Add($"تلاش بعدی: {HubStatusRow.FormatPersianTimestamp(nextAt)}");
                }

                return string.Join(" · ", parts);
            }

            if (OutboxDepth > 0)
            {
                return FormattableString.Invariant($"{OutboxDepth:N0} رویداد منتظر ارسال به ابر");
            }

            if (LastSuccessAtUtc is DateTimeOffset successAt)
            {
                return $"صف خالی · آخرین ارسال موفق: {HubStatusRow.FormatPersianTimestamp(successAt)}";
            }

            return "صف ارسال خالی است.";
        }
    }
}

public static class ReplicationMapper
{
    public static HubReplicationStatusRow Map(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("Hub replication response must be a JSON object.");
        }

        var status = RequiredString(root, "status");
        var chip = RequiredString(root, "chip");
        var outboxDepth = NonNegativeInt64(root, "outbox_depth", defaultValue: 0);
        var consecutiveFailures = NonNegativeInt64(root, "consecutive_failures", defaultValue: 0);

        var writerFenced = false;
        if (root.TryGetProperty("writer_fenced", out var wfEl))
        {
            if (wfEl.ValueKind == JsonValueKind.True)
            {
                writerFenced = true;
            }
            else if (wfEl.ValueKind != JsonValueKind.False && wfEl.ValueKind != JsonValueKind.Null)
            {
                throw new JsonException("Replication field writer_fenced must be a boolean.");
            }
        }

        return new HubReplicationStatusRow(
            Status: status,
            Chip: chip,
            OutboxDepth: outboxDepth,
            ConsecutiveFailures: consecutiveFailures,
            WriterFenced: writerFenced,
            LastAttemptAtUtc: OptionalTimestamp(root, "last_attempt_at_utc"),
            LastSuccessAtUtc: OptionalTimestamp(root, "last_success_at_utc"),
            NextAttemptAtUtc: OptionalTimestamp(root, "next_attempt_at_utc"),
            LastStatus: OptionalString(root, "last_status"),
            LastReason: OptionalString(root, "last_reason"));
    }

    private static string RequiredString(JsonElement parent, string name)
    {
        var value = OptionalString(parent, name);
        return value ?? throw new JsonException($"Replication field {name} must be a non-empty string.");
    }

    private static string? OptionalString(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            throw new JsonException($"Replication field {name} must be a string.");
        }

        var text = value.GetString();
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    private static long NonNegativeInt64(JsonElement parent, string name, long defaultValue)
    {
        if (!parent.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return defaultValue;
        }

        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt64(out var parsed) || parsed < 0)
        {
            throw new JsonException($"Replication field {name} must be a non-negative integer.");
        }

        return parsed;
    }

    private static DateTimeOffset? OptionalTimestamp(JsonElement parent, string name)
    {
        var raw = OptionalString(parent, name);
        return raw is not null && DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dto)
            ? dto
            : null;
    }
}
