using Kandoo.App;
using Xunit;

namespace Kandoo.App.Tests;

// These tests use fictional identities and temporary folders; no backup is created.
public sealed class SetupConfigurationTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "kandoo-setup-config-" + Guid.NewGuid());

    [Fact]
    public void ValidConfigurationRoundTripsWithoutTokenOrDemoCode()
    {
        var store = new SetupConfigurationStore(_folder);
        var settings = SetupConfiguration.Create(" Fictional Shop ", " Fictional Manager ",
            "۰۹۱۲۳۴۵۶۷۸۹", Path.Combine(_folder, "backups"), "daily");
        store.Save(settings);
        Assert.Equal(settings, store.Load());
        Assert.Equal("+989123456789", settings.ManagerPhone);
        Assert.Equal("Fictional Shop", settings.StoreName);
        var json = File.ReadAllText(Path.Combine(_folder, SetupConfigurationStore.FileName));
        Assert.DoesNotContain("token", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("code", json, StringComparison.OrdinalIgnoreCase);
        Assert.False(Directory.Exists(settings.BackupDirectory));
    }

    [Fact]
    public void InvalidConfigurationDoesNotReplaceExistingSettings()
    {
        var store = new SetupConfigurationStore(_folder);
        var valid = SetupConfiguration.Create("Fictional Shop", "Fictional Manager", "09123456789",
            Path.Combine(_folder, "backup"), "weekly");
        store.Save(valid);
        Assert.Throws<ArgumentException>(() => store.Save(valid with { BackupSchedule = "hourly" }));
        Assert.Equal(valid, store.Load());
        Assert.Throws<ArgumentException>(() => SetupConfiguration.Create("Shop", "Manager", "09123456789", "relative", "daily"));
        Assert.Throws<ArgumentException>(() => SetupConfiguration.Create("Shop", "Manager", "bad", _folder, "daily"));
    }

    [Fact]
    public void CorruptOrMissingSettingsReturnNull()
    {
        var store = new SetupConfigurationStore(_folder);
        Assert.Null(store.Load());
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, SetupConfigurationStore.FileName), "not json");
        Assert.Null(store.Load());
    }

    public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }
}
