using System.Text.RegularExpressions;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// PO-12 (PO test 2026-12-11): no technical word («هاب», HTTP codes, token names, English error text)
/// reaches a store user on the setup wizard and the device list. Only string literals and XAML
/// attributes are checked, not comments. Source-pinned like the other App tests.
/// </summary>
public sealed class PO12TechnicalWordsTests
{
    private static readonly Regex PersianHubInLiteral = new("\"[^\"\\n]*هاب[^\"\\n]*\"", RegexOptions.Compiled);

    private static string Read(string relativePath) =>
        File.ReadAllText(Path.Combine(FindRepoRoot(), relativePath));

    [Theory]
    [InlineData("src/Kandoo.App/SetupWizardPage.xaml.cs")]
    [InlineData("src/Kandoo.App/SetupWizardPage.xaml")]
    [InlineData("src/Kandoo.App/Logic/DeviceModels.cs")]
    [InlineData("src/Kandoo.App/DevicesPage.xaml.cs")]
    [InlineData("src/Kandoo.App/DevicesPage.xaml")]
    public void NoPersianHubWordInAStringTheStoreCanSee(string path)
    {
        Assert.DoesNotMatch(PersianHubInLiteral, Read(path));
    }

    [Fact]
    public void TheWizardNeverPutsAnExceptionMessageOnTheScreen()
    {
        var source = Read("src/Kandoo.App/SetupWizardPage.xaml.cs");
        Assert.DoesNotContain("\" + exception.Message", source, StringComparison.Ordinal);
    }

    [Fact]
    public void TheStoreOwnComputerIsCalledWhatTheStoreCallsIt()
    {
        var source = Read("src/Kandoo.App/Logic/DeviceModels.cs");
        Assert.Contains("کامپیوتر اصلی فروشگاه (مالک)", source, StringComparison.Ordinal);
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
