using Xunit;

using System.Text.RegularExpressions;

namespace Kandoo.App.Tests;

/// <summary>
/// PO 2026-12-01 §5 — assets/brand/kandoo.ico must be the one brand mark everywhere in Windows:
/// the app exe (ApplicationIcon), the loose copy next to it (WindowChrome AppWindow icon), the
/// installer (SetupIconFile → also the uninstaller), Add/Remove Programs (ARP
/// DisplayIcon/UninstallDisplayIcon), and every Start Menu / Desktop shortcut. The runtime
/// counterpart (installed files, registry icon, ARP entry) is asserted by the Installer smoke
/// test in CI; this test pins the repository wiring so a regression fails at PR time.
/// </summary>
public sealed class KandooBrandIconWiringTests
{
    private static string RepoFile(string relative) =>
        File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(relative));

    [Fact]
    public void BrandIco_Exists_AndIsAValidIco()
    {
        var path = P31VectorReplayTests.FindRepositoryFile("assets/brand/kandoo.ico");
        var bytes = File.ReadAllBytes(path);
        Assert.True(bytes.Length >= 6, "kandoo.ico is too small to be an ICO");
        Assert.Equal(0, bytes[0]);
        Assert.Equal(0, bytes[1]);
        Assert.Equal(1, bytes[2]); // 1 == icon (not 2 == cursor)
        Assert.Equal(0, bytes[3]);
        var imageCount = bytes[4] + (bytes[5] << 8);
        Assert.True(imageCount >= 4, $"kandoo.ico carries {imageCount} image(s); expected the multi-size brand mark");
    }

    [Fact]
    public void Csproj_WiresExeIconAndLooseCopy()
    {
        var csproj = RepoFile("src/Kandoo.App/Kandoo.App.csproj");
        Assert.Contains("<ApplicationIcon>..\\..\\assets\\brand\\kandoo.ico</ApplicationIcon>", csproj);
        Assert.Matches(new Regex(
            "<None Include=\"..\\\\..\\\\assets\\\\brand\\\\kandoo.ico\"[^>]*CopyToPublishDirectory=\"PreserveNewest\"",
            RegexOptions.CultureInvariant), csproj);
    }

    [Fact]
    public void Installer_UsesBrandIcon_Everywhere()
    {
        var iss = RepoFile("packaging/HubPilot/KandooHub.Installer.iss");
        Assert.Contains("SetupIconFile={#BrandIcon}", iss);
        Assert.Contains("#define BrandIcon \"..\\..\\assets\\brand\\kandoo.ico\"", iss);
        Assert.Contains("UninstallDisplayIcon={app}\\app\\kandoo.ico", iss);

        // Every shortcut created by the installer carries the brand icon explicitly (the
        // Start Menu app entry, the uninstall entry, the optional desktop icon).
        var iconLines = Regex.Matches(iss, "IconFilename:[^\"\\n]*kandoo.ico").Count;
        Assert.True(iconLines >= 3, $"expected >= 3 IconFilename: ...kandoo.ico entries, found {iconLines}");

        // No shortcut may fall back to an exe/default icon placeholder.
        Assert.DoesNotContain("IconFilename: \"{app}\\app\\{#MyAppExeName}\"", iss);
    }

    [Fact]
    public void WindowChrome_SetsAppWindowIcon_FromLooseCopy()
    {
        var chrome = RepoFile("src/Kandoo.App/Platforms/Windows/WindowChrome.cs");
        Assert.Contains("appWindow.SetIcon(iconPath)", chrome);
        Assert.Contains("kandoo.ico", chrome);
    }
}
