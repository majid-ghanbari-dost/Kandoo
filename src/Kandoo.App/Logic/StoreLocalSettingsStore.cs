using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kandoo.Core;

namespace Kandoo.App;

public sealed record StoreLocalSettingsRecord(
    [property: JsonPropertyName("store_name")] string StoreName,
    [property: JsonPropertyName("manager_name")] string ManagerName,
    [property: JsonPropertyName("manager_phone")] string ManagerPhone,
    [property: JsonPropertyName("sms_enabled")] bool SmsEnabled,
    [property: JsonPropertyName("sms_sender_line")] string SmsSenderLine,
    [property: JsonPropertyName("sms_test_phone")] string SmsTestPhone,
    [property: JsonPropertyName("backup_directory")] string BackupDirectory,
    [property: JsonPropertyName("backup_schedule")] string BackupSchedule,
    [property: JsonPropertyName("default_print_customer_invoice")] bool DefaultPrintCustomerInvoice,
    [property: JsonPropertyName("printer_name")] string PrinterName,
    [property: JsonPropertyName("capture_enabled")] bool CaptureEnabled,
    [property: JsonPropertyName("spool_directory")] string SpoolDirectory,
    [property: JsonPropertyName("capture_directory")] string CaptureDirectory)
{
    public static StoreLocalSettingsRecord CreateDefault(string appDataDirectory) => new(
        StoreName: string.Empty,
        ManagerName: string.Empty,
        ManagerPhone: string.Empty,
        SmsEnabled: false,
        SmsSenderLine: string.Empty,
        SmsTestPhone: string.Empty,
        BackupDirectory: Path.Combine(appDataDirectory, "backups"),
        BackupSchedule: "هر شب ساعت ۲۳:۰۰ + پشتیبان دوره‌ای هاب",
        DefaultPrintCustomerInvoice: false,
        PrinterName: string.Empty,
        CaptureEnabled: false,
        SpoolDirectory: @"C:\Windows\System32\spool\PRINTERS",
        CaptureDirectory: Path.Combine(appDataDirectory, "captures"));
}

/// <summary>
/// Durable local store for C-WIN-B #3 Settings (Store Profile, write-only SMS config metadata,
/// Backup folder/schedule, and Printer/Capture paths). Never stores or echoes SMS API keys.
/// </summary>
public sealed class StoreLocalSettingsStore
{
    public const string FileName = "kandoo.store-settings.v1.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly string _appDataDirectory;
    private readonly string _defaultDataRoot;

    public StoreLocalSettingsStore(string? appDataDirectory = null, string? defaultDataRoot = null)
    {
        var hasExplicitAppData = !string.IsNullOrWhiteSpace(appDataDirectory);
        _appDataDirectory = hasExplicitAppData
            ? appDataDirectory!
            : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        _defaultDataRoot = !string.IsNullOrWhiteSpace(defaultDataRoot)
            ? defaultDataRoot!.Trim()
            : hasExplicitAppData
                ? _appDataDirectory
                : ResolveInstalledDataRoot(configuredDataDirectory: null, localApplicationData: _appDataDirectory);
    }

    public string FilePath => Path.Combine(_appDataDirectory, FileName);
    public string DefaultDataRoot => _defaultDataRoot;

    public StoreLocalSettingsRecord Load()
    {
        var defaults = ApplySetupWizardFallbacks(
            StoreLocalSettingsRecord.CreateDefault(_defaultDataRoot),
            TryLoadSetupConfiguration());
        if (!File.Exists(FilePath))
        {
            return defaults;
        }

        try
        {
            var json = File.ReadAllText(FilePath);
            var loaded = JsonSerializer.Deserialize<StoreLocalSettingsRecord>(json, JsonOptions);
            if (loaded is null)
            {
                return defaults;
            }

            return loaded with
            {
                StoreName = string.IsNullOrWhiteSpace(loaded.StoreName)
                    ? defaults.StoreName
                    : loaded.StoreName.Trim(),
                ManagerName = string.IsNullOrWhiteSpace(loaded.ManagerName)
                    ? defaults.ManagerName
                    : loaded.ManagerName.Trim(),
                ManagerPhone = string.IsNullOrWhiteSpace(loaded.ManagerPhone)
                    ? defaults.ManagerPhone
                    : loaded.ManagerPhone.Trim(),
                BackupDirectory = string.IsNullOrWhiteSpace(loaded.BackupDirectory)
                    ? defaults.BackupDirectory
                    : loaded.BackupDirectory.Trim(),
                BackupSchedule = string.IsNullOrWhiteSpace(loaded.BackupSchedule)
                    ? defaults.BackupSchedule
                    : loaded.BackupSchedule.Trim(),
                SpoolDirectory = string.IsNullOrWhiteSpace(loaded.SpoolDirectory)
                    ? defaults.SpoolDirectory
                    : loaded.SpoolDirectory.Trim(),
                CaptureDirectory = string.IsNullOrWhiteSpace(loaded.CaptureDirectory)
                    ? defaults.CaptureDirectory
                    : loaded.CaptureDirectory.Trim()
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return defaults;
        }
    }

    public static string FormatSetupScheduleLabel(string? scheduleCode) => scheduleCode switch
    {
        "weekly" => "هفتگی + پشتیبان دوره‌ای هاب",
        "daily" => "روزانه (هر شب ساعت ۲۳:۰۰ + پشتیبان دوره‌ای هاب)",
        _ => "هر شب ساعت ۲۳:۰۰ + پشتیبان دوره‌ای هاب"
    };

    private SetupConfiguration? TryLoadSetupConfiguration()
    {
        try
        {
            return new SetupConfigurationStore(_appDataDirectory).Load();
        }
        catch
        {
            return null;
        }
    }

    private static StoreLocalSettingsRecord ApplySetupWizardFallbacks(
        StoreLocalSettingsRecord defaults,
        SetupConfiguration? setup)
    {
        if (setup is null)
        {
            return defaults;
        }

        var displayPhone = setup.ManagerPhone is not null &&
                           setup.ManagerPhone.Length == 13 &&
                           setup.ManagerPhone.StartsWith("+989", StringComparison.Ordinal)
            ? "0" + setup.ManagerPhone[3..]
            : HubConnectionResolver.NormalizeAsciiDigits(setup.ManagerPhone);

        return defaults with
        {
            StoreName = setup.StoreName,
            ManagerName = setup.ManagerName,
            ManagerPhone = displayPhone,
            BackupDirectory = string.IsNullOrWhiteSpace(setup.BackupDirectory)
                ? defaults.BackupDirectory
                : setup.BackupDirectory,
            BackupSchedule = FormatSetupScheduleLabel(setup.BackupSchedule)
        };
    }

    public StoreLocalSettingsRecord Save(StoreLocalSettingsRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        Directory.CreateDirectory(_appDataDirectory);

        var defaults = StoreLocalSettingsRecord.CreateDefault(_defaultDataRoot);
        var normalized = new StoreLocalSettingsRecord(
            StoreName: record.StoreName?.Trim() ?? string.Empty,
            ManagerName: record.ManagerName?.Trim() ?? string.Empty,
            ManagerPhone: HubConnectionResolver.NormalizeAsciiDigits(record.ManagerPhone),
            SmsEnabled: record.SmsEnabled,
            SmsSenderLine: HubConnectionResolver.NormalizeAsciiDigits(record.SmsSenderLine),
            SmsTestPhone: HubConnectionResolver.NormalizeAsciiDigits(record.SmsTestPhone),
            BackupDirectory: string.IsNullOrWhiteSpace(record.BackupDirectory)
                ? defaults.BackupDirectory
                : record.BackupDirectory.Trim(),
            BackupSchedule: string.IsNullOrWhiteSpace(record.BackupSchedule)
                ? defaults.BackupSchedule
                : record.BackupSchedule.Trim(),
            DefaultPrintCustomerInvoice: record.DefaultPrintCustomerInvoice,
            PrinterName: record.PrinterName?.Trim() ?? string.Empty,
            CaptureEnabled: record.CaptureEnabled,
            SpoolDirectory: string.IsNullOrWhiteSpace(record.SpoolDirectory)
                ? defaults.SpoolDirectory
                : record.SpoolDirectory.Trim(),
            CaptureDirectory: string.IsNullOrWhiteSpace(record.CaptureDirectory)
                ? defaults.CaptureDirectory
                : record.CaptureDirectory.Trim());

        var json = JsonSerializer.Serialize(normalized, JsonOptions);
        File.WriteAllText(FilePath, json);
        return normalized;
    }

    public static int CountPendingCaptureReviewManifests(string? captureDirectory)
    {
        if (string.IsNullOrWhiteSpace(captureDirectory) || !Directory.Exists(captureDirectory))
        {
            return 0;
        }

        try
        {
            var count = 0;
            foreach (var file in Directory.EnumerateFiles(captureDirectory, "*.review.json", SearchOption.TopDirectoryOnly))
            {
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(file));
                    if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                        doc.RootElement.TryGetProperty("status", out var statusProp) &&
                        statusProp.ValueKind == JsonValueKind.String &&
                        string.Equals(statusProp.GetString(), "REVIEW", StringComparison.Ordinal))
                    {
                        count++;
                    }
                }
                catch (Exception ex) when (ex is IOException or JsonException)
                {
                }
            }

            return count;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return 0;
        }
    }

    /// <summary>
    /// Resolves the active Kandoo installation data root per <see cref="KandooDataPaths"/> (Decision 64),
    /// refusing any folder inside <paramref name="installDirectory"/> when supplied.
    /// </summary>
    public static string ResolveInstalledDataRoot(
        string? configuredDataDirectory = null,
        string? localApplicationData = null,
        string? installDirectory = null)
    {
        var fallback = KandooDataPaths.DefaultRoot(localApplicationData);
        var candidate = string.IsNullOrWhiteSpace(configuredDataDirectory)
            ? fallback
            : configuredDataDirectory.Trim();

        try
        {
            var normalized = Path.TrimEndingDirectorySeparator(Path.GetFullPath(candidate));
            if (!string.IsNullOrWhiteSpace(installDirectory) &&
                KandooDataPaths.IsSameOrInside(normalized, installDirectory))
            {
                return Path.TrimEndingDirectorySeparator(Path.GetFullPath(fallback));
            }

            return normalized;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return fallback;
        }
    }

    /// <summary>
    /// Locates the local Hub SQLite database across both the <see cref="KandooDataPaths"/> layout
    /// (<c>hub.db</c> inside the configured/default Kandoo data root) and legacy dev paths (<c>kandoo-hub.db</c>).
    /// </summary>
    public static string? FindHubDatabasePath(
        string? configuredDataDirectory = null,
        string? localApplicationData = null,
        string? appBaseDirectory = null)
    {
        var effectiveLocal = string.IsNullOrWhiteSpace(localApplicationData)
            ? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
            : localApplicationData;
        var effectiveBase = string.IsNullOrWhiteSpace(appBaseDirectory)
            ? AppContext.BaseDirectory
            : appBaseDirectory;

        var candidates = new List<string>(8);
        if (!string.IsNullOrWhiteSpace(configuredDataDirectory))
        {
            var trimmed = configuredDataDirectory.Trim();
            candidates.Add(Path.Combine(trimmed, "hub.db"));
            candidates.Add(Path.Combine(trimmed, "kandoo-hub.db"));
        }

        var defaultDataRoot = KandooDataPaths.DefaultRoot(effectiveLocal);
        candidates.Add(Path.Combine(defaultDataRoot, "hub.db"));
        candidates.Add(Path.Combine(defaultDataRoot, "kandoo-hub.db"));

        if (!string.IsNullOrWhiteSpace(effectiveLocal))
        {
            candidates.Add(Path.Combine(effectiveLocal, "kandoo-hub.db"));
            candidates.Add(Path.Combine(effectiveLocal, "KandooHub", "kandoo-hub.db"));
        }

        if (!string.IsNullOrWhiteSpace(effectiveBase))
        {
            candidates.Add(Path.Combine(effectiveBase, "hub.db"));
            candidates.Add(Path.Combine(effectiveBase, "kandoo-hub.db"));
        }

        return candidates.FirstOrDefault(File.Exists);
    }
}
