using Xunit;

namespace Kandoo.App.Tests;

public sealed class PO28ConnectionAndColumnTests
{
    [Fact]
    public void A_Paired_Phone_Is_Connected_For_Every_Store_Page()
    {
        var folder = Path.Combine(Path.GetTempPath(), "kandoo-po28-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = Guid.NewGuid();
            PhonePairingBridge.Publish(
                new PhonePairingRecord(store, Guid.NewGuid(), "http://192.168.1.10:54573", store.ToString("D"),
                    "session", "credential", "SELLER"),
                folder);

            var settings = HubConnectionResolver.Resolve(null, folder);

            Assert.NotNull(settings);
            Assert.Equal(store, settings!.StoreId);
            Assert.Equal("session", settings.SessionToken);
            Assert.Equal("http://192.168.1.10:54573", settings.BaseUrl);
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    // Source-pinned: this is not a run-time layout test.
    [Fact]
    public void A_Tab_Switch_Also_Fits_The_Content_Column()
    {
        var navigation = File.ReadAllText(
            P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/KandooNavigation.cs"));

        Assert.Contains("navigation.Popped +=", navigation, StringComparison.Ordinal);
        Assert.Contains("ContentColumnFit.Apply(revealed);", navigation, StringComparison.Ordinal);
    }
}
