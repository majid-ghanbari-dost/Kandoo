using System.Text;
using Xunit;

namespace Kandoo.App.Tests;

public sealed class M030ReviewQueueSurfaceTests
{
    [Fact]
    public void StoreQueueAutomaticallyLoadsRealServiceAndKeepsToolsDevGated()
    {
        var code = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/ReviewQueuePage.xaml.cs"), Encoding.UTF8);
        Assert.Contains("DataSourceDevSection.IsVisible = DevToolsGate.Enabled;", code, StringComparison.Ordinal);
        Assert.Contains("if (!DevToolsGate.Enabled) _coordinator.UseReal();", code, StringComparison.Ordinal);
        Assert.Contains("await LoadQueueAsync();", code[code.IndexOf("protected override async void OnAppearing()", StringComparison.Ordinal)..code.IndexOf("private void UpdateModePresentation()", StringComparison.Ordinal)], StringComparison.Ordinal);
        Assert.DoesNotContain("StatusLabel.Text = exception.Message;\n            ListCopyReportButton", code, StringComparison.Ordinal);
    }
}
