using Xunit;

namespace Kandoo.App.Tests;

public sealed class WindowsStartupDiagnosticsTests
{
    [Fact]
    public void ProgramRegistersDiagnosticsBeforeStartingWinUi()
    {
        var program = Read("src/Kandoo.App/Program.cs");
        Assert.True(program.IndexOf("WindowsStartupDiagnostics.Register()", StringComparison.Ordinal)
            < program.IndexOf("Microsoft.UI.Xaml.Application.Start", StringComparison.Ordinal));
        Assert.Contains("program.windows.startup.failed", program, StringComparison.Ordinal);
        Assert.Contains("winui.application.start.callback.failed", program, StringComparison.Ordinal);
    }

    [Fact]
    public void EarlyDiagnosticsCaptureUnhandledFailuresWithoutDependingOnMauiFileSystem()
    {
        var diagnostics = Read("src/Kandoo.App/WindowsStartupDiagnostics.cs");
        Assert.Contains("AppDomain.CurrentDomain.UnhandledException", diagnostics, StringComparison.Ordinal);
        Assert.Contains("TaskScheduler.UnobservedTaskException", diagnostics, StringComparison.Ordinal);
        Assert.Contains("Environment.SpecialFolder.LocalApplicationData", diagnostics, StringComparison.Ordinal);
        Assert.DoesNotContain("FileSystem.AppDataDirectory", diagnostics, StringComparison.Ordinal);
    }

    [Fact]
    public void WindowsSmokeRequiresAVisibleWindowHandle()
    {
        var workflow = Read(".github/workflows/ci.yml");
        Assert.Contains("FindVisibleWindow", workflow, StringComparison.Ordinal);
        Assert.Contains("SMOKE_MAUI_WINDOW_PASS", workflow, StringComparison.Ordinal);
        Assert.Contains("M025_WINDOW_REOPEN_FAILED", workflow, StringComparison.Ordinal);
    }

    private static string Read(string path) =>
        File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(path));
}
