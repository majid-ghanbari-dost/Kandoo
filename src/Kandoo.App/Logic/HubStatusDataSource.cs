using System.Globalization;
using System.Text.Json;
using Kandoo.Core;

namespace Kandoo.App;

/// <summary>Data source for Hub operational status (<c>/status/v0</c>) and period stats (<c>/stats/v0</c>).</summary>
public sealed class HubStatusDataSource
{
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

    public static string BuildBackupFileName(DateTimeOffset utcNow, Guid? backupId = null) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"kandoo-hub-{utcNow.ToUniversalTime():yyyyMMddTHHmmssZ}-{(backupId ?? Guid.NewGuid()):N}.db");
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
        var tehran = timestampUtc.ToOffset(TimeSpan.FromMinutes(210));
        var jalali = JalaliDateConverter.FromGregorian(tehran.Year, tehran.Month, tehran.Day);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{jalali.Year:0000}/{jalali.Month:00}/{jalali.Day:00} ساعت {tehran.Hour:00}:{tehran.Minute:00}");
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
            versionVal = OptionalString(verObj, "value");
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
