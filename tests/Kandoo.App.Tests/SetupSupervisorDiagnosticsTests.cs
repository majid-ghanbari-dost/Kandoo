using Xunit;

namespace Kandoo.App.Tests;

public sealed class SetupSupervisorDiagnosticsTests
{
    [Fact]
    public void HubStartupFailureLogsSupervisorDetailWithoutDisplayingIt()
    {
        var source = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/SetupWizardPage.xaml.cs"));
        var start = source.IndexOf("if (_hubBaseUrl is null)", StringComparison.Ordinal);
        var end = source.IndexOf("_hubProcess = supervisor;", start, StringComparison.Ordinal);
        Assert.True(start >= 0 && end > start);
        var failure = source[start..end];
        Assert.Contains("AppCrashReports.LogNote", failure, StringComparison.Ordinal);
        Assert.Contains("supervisor.LastError", failure, StringComparison.Ordinal);
        Assert.Contains("سرویس کندو در زمان راه‌اندازی در دسترس نشد", failure, StringComparison.Ordinal);
        Assert.DoesNotContain("throw new InvalidOperationException(supervisor.LastError", failure, StringComparison.Ordinal);
    }
}
