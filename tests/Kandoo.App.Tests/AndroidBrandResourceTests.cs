using System.Buffers.Binary;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// M-015 §3 regression checks for Android launcher and splash wiring. The fixture
/// assets are the owner's committed brand files, not generated replacements.
/// </summary>
public sealed class AndroidBrandResourceTests
{
    [Fact]
    public void Android_Launcher_And_Splash_Use_Owner_Assets_On_Cream()
    {
        var project = Read("src/Kandoo.App/Kandoo.App.csproj");
        var adaptive = Read("src/Kandoo.App/Platforms/Android/Resources/mipmap-anydpi-v26/ic_launcher.xml");
        var legacy = Read("src/Kandoo.App/Platforms/Android/Resources/mipmap-anydpi/ic_launcher.xml");
        var colors = Read("src/Kandoo.App/Platforms/Android/Resources/values/colors.xml");

        Assert.Contains("assets\\brand\\kandoo-logo-128.png", project, StringComparison.Ordinal);
        Assert.Contains("Resources\\Splash\\kandoo_splash.png", project, StringComparison.Ordinal);
        Assert.Contains("Color=\"#FFF8E7\"", project, StringComparison.Ordinal);
        Assert.Contains("@drawable/kandoo_launcher_foreground", adaptive, StringComparison.Ordinal);
        Assert.DoesNotContain("monochrome", adaptive, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("@drawable/kandoo_launcher_foreground", legacy, StringComparison.Ordinal);
        Assert.Contains("#FFF8E7", colors, StringComparison.OrdinalIgnoreCase);

        var officialForeground = RepositoryFile("assets/brand/android-adaptive-foreground-432.png");
        var androidForeground = RepositoryFile(
            "src/Kandoo.App/Platforms/Android/Resources/drawable-nodpi/kandoo_launcher_foreground.png");
        Assert.Equal(File.ReadAllBytes(officialForeground), File.ReadAllBytes(androidForeground));
        Assert.True(File.Exists(RepositoryFile("assets/brand/kandoo-logo-128.png")));
    }

    [Fact]
    public void Adaptive_Foreground_Is_The_Transparent_Owner_432Pixel_PNG()
    {
        using var stream = File.OpenRead(
            RepositoryFile("assets/brand/android-adaptive-foreground-432.png"));
        Span<byte> header = stackalloc byte[26];
        Assert.Equal(header.Length, stream.Read(header));
        Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, header[..8].ToArray());
        Assert.Equal(432, (int)BinaryPrimitives.ReadUInt32BigEndian(header[16..20]));
        Assert.Equal(432, (int)BinaryPrimitives.ReadUInt32BigEndian(header[20..24]));
        Assert.Equal(6, header[25]); // PNG color type 6 is RGBA: alpha keeps the foreground transparent.
    }

    private static string Read(string relativePath) => File.ReadAllText(RepositoryFile(relativePath));

    private static string RepositoryFile(string relativePath) =>
        P31VectorReplayTests.FindRepositoryFile(relativePath);
}
