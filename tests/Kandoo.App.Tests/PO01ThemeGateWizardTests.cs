using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// PO-01 build-failing gate for the setup wizard (PO screens 34, 35): the stepper and the status
/// line are painted in code with the colours of the theme active when painted, so they must be
/// painted again when the theme changes. Source-pinned like the other App tests.
/// </summary>
public sealed class PO01ThemeGateWizardTests
{
    private const string Page = "src/Kandoo.App/SetupWizardPage.xaml.cs";

    [Fact]
    public void SetupWizard_RepaintsTheStepperAndStatusWhenTheThemeChanges()
    {
        var source = File.ReadAllText(Path.Combine(FindRepoRoot(), Page));
        Assert.Contains("app.RequestedThemeChanged += OnThemeChanged;", source, StringComparison.Ordinal);
        Assert.Contains("app.RequestedThemeChanged -= OnThemeChanged;", source, StringComparison.Ordinal);
        Assert.Contains("SetStep(_currentStep);", source, StringComparison.Ordinal);
        Assert.Contains("StatusLabel.TextColor = _statusIsError ? ThemedErrorText : ThemedStatusMuted;", source, StringComparison.Ordinal);
    }

    [Fact]
    public void SetupWizard_RemembersWhatItPaintedSoItCanPaintItAgain()
    {
        var source = File.ReadAllText(Path.Combine(FindRepoRoot(), Page));
        Assert.Contains("_currentStep = step;", source, StringComparison.Ordinal);
        Assert.Contains("_statusIsError = isError;", source, StringComparison.Ordinal);
    }

    private static string FindRepoRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "Kandoo.sln")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("Could not locate Kandoo.sln from test base directory.");
    }
}
