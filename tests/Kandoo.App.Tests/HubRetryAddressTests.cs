using Kandoo.App;
using Xunit;

namespace Kandoo.App.Tests;

public sealed class HubRetryAddressTests
{
    [Fact]
    public void LocalPageSettingsRereadTheSavedPortOnEachResolution()
    {
        var folder = Path.Combine(Path.GetTempPath(), "kandoo-retry-" + Guid.NewGuid().ToString("N"));
        try
        {
            var settings = new HubConnectionSettings("http://localhost:54573", Guid.NewGuid(), "synthetic-token");
            HubConnectionResolver.SaveHubBaseUrl("http://localhost:54574", folder);
            Assert.Equal("http://localhost:54574", HubConnectionResolver.Resolve(settings, folder)!.BaseUrl);
            HubConnectionResolver.SaveHubBaseUrl("http://localhost:54575", folder);
            Assert.Equal("http://localhost:54575", HubConnectionResolver.Resolve(settings, folder)!.BaseUrl);
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }

    [Fact]
    public void RemoteEndpointsAreNotReplacedByLocalOrUnrelatedSavedEndpoints()
    {
        var folder = Path.Combine(Path.GetTempPath(), "kandoo-retry-" + Guid.NewGuid().ToString("N"));
        try
        {
            var settings = new HubConnectionSettings("https://hub.invalid:8443", Guid.NewGuid(), "synthetic-token");
            HubConnectionResolver.SaveHubBaseUrl("http://localhost:54574", folder);
            Assert.Equal(settings.BaseUrl, HubConnectionResolver.Resolve(settings, folder)!.BaseUrl);
            HubConnectionResolver.SaveHubBaseUrl("https://other.invalid:8443", folder);
            var local = settings with { BaseUrl = "http://localhost:54573" };
            Assert.Equal(local.BaseUrl, HubConnectionResolver.Resolve(local, folder)!.BaseUrl);
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }
}
