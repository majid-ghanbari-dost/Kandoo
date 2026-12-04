using System.Text.Json;

namespace Kandoo.App;

/// <summary>
/// First-run details saved locally for the Hub integration. A saved schedule is a
/// preference only: it does not itself enable or create backups.
/// </summary>
public sealed record SetupConfiguration(
    string StoreName, string ManagerName, string ManagerPhone,
    string BackupDirectory, string BackupSchedule)
{
    public static SetupConfiguration Create(string? storeName, string? managerName,
        string? managerPhone, string? backupDirectory, string? backupSchedule)
    {
        if (string.IsNullOrWhiteSpace(storeName) || string.IsNullOrWhiteSpace(managerName))
            throw new ArgumentException("نام فروشگاه و مدیر الزامی است.");
        if (!CustomerPhone.TryNormalize(managerPhone, out var phone))
            throw new ArgumentException("شماره موبایل مدیر معتبر نیست.");
        if (string.IsNullOrWhiteSpace(backupDirectory) || !Path.IsPathFullyQualified(backupDirectory.Trim()))
            throw new ArgumentException("مسیر پشتیبان باید کامل و مطلق باشد.");
        if (backupSchedule is not ("daily" or "weekly"))
            throw new ArgumentException("برنامه پشتیبان را انتخاب کنید.");

        return new SetupConfiguration(storeName.Trim(), managerName.Trim(), phone,
            Path.GetFullPath(backupDirectory.Trim()), backupSchedule);
    }

    // Owner order (2026-12-04, image 13): the backup-schedule dropdown must never show an
    // empty box. These two pure mappings connect the saved preference to the picker index,
    // so the wizard, the capture script and the tests share ONE definition:
    //   "daily" (روزانه) = index 0 — also the default when nothing valid is saved;
    //   "weekly" (هفتگی) = index 1.
    public static int ScheduleIndexOf(string? backupSchedule) => backupSchedule == "weekly" ? 1 : 0;

    public static string? ScheduleAt(int selectedIndex) => selectedIndex switch
    {
        0 => "daily",
        1 => "weekly",
        _ => null,
    };
}

/// <summary>Stores setup preferences atomically, without storing a verification code or token.</summary>
public sealed class SetupConfigurationStore
{
    public const string FileName = "kandoo.setup.v1.json";
    private readonly string _directory;
    private static readonly JsonSerializerOptions Options = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    public SetupConfigurationStore(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        _directory = directory;
    }

    public void Save(SetupConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var validated = SetupConfiguration.Create(configuration.StoreName, configuration.ManagerName,
            configuration.ManagerPhone, configuration.BackupDirectory, configuration.BackupSchedule);
        Directory.CreateDirectory(_directory);
        var path = Path.Combine(_directory, FileName);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(validated, Options));
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    public SetupConfiguration? Load()
    {
        var path = Path.Combine(_directory, FileName);
        if (!File.Exists(path)) return null;
        try
        {
            var value = JsonSerializer.Deserialize<SetupConfiguration>(File.ReadAllText(path), Options);
            return value is null ? null : SetupConfiguration.Create(value.StoreName, value.ManagerName,
                value.ManagerPhone, value.BackupDirectory, value.BackupSchedule);
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }
}
