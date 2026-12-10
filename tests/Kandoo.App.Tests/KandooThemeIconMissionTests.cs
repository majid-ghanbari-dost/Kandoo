using System.Text;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// PO 2026-12-03 mission 3 contract pins for the owner theme icons.
///
/// The owner supplied the reference art (kando-test01 «تصاویر/moon.png» + «sun.png», pure-black
/// glyphs with anti-aliased alpha) and ordered the top-bar moon/sun to use it. The first asset
/// drop (ce65f7c) was generated with an alpha threshold that silently dropped ~30% of the
/// anti-aliased silhouette; the committed fix is the alpha-exact CI regenerator
/// (scripts/Update-ThemeIcons.ps1) wired into the stage2-evidence job, which rewrites the two
/// assets from the reference art and lands them on the branch without any threshold step.
///
/// These tests pin the CONTRACT, not the exact bytes: file layout, square 64 px 8-bit RGBA
/// PNGs, the light/dark tint policy (moon stays black on the light bar; the sun is flattened
/// to the dark-theme text color #F4EBDD because it only renders on the dark bar), the
/// csproj→top-bar wiring at the 22×22 DIP box with preserved aspect ratio, and a regenerator
/// script that resamples (interpolated, no threshold). The pixel-exact silhouette itself is
/// enforced by the regenerator running in CI, because the audit sandbox cannot push binaries.
/// </summary>
public sealed class KandooThemeIconMissionTests
{
    private static string RepoRoot()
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

    private static byte[] ReadAsset(string fileName) =>
        File.ReadAllBytes(Path.Combine(RepoRoot(), "assets", "brand", fileName));

    private static (int Width, int Height, int BitDepth, int ColorType) ParseIhdr(byte[] png)
    {
        // PNG signature (8 bytes) + IHDR chunk header (4 length + 4 type) → dimensions at
        // offset 16..23 big-endian, then bit depth (24) and color type (25).
        byte[] signature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        Assert.True(png.Length > 26, $"{nameof(png)} too small to be a PNG");
        Assert.Equal(signature, png[..8].ToArray());
        Assert.Equal("IHDR", Encoding.ASCII.GetString(png[12..16]));
        int width = (png[16] << 24) | (png[17] << 16) | (png[18] << 8) | png[19];
        int height = (png[20] << 24) | (png[21] << 16) | (png[22] << 8) | png[23];
        return (width, height, png[24], png[25]);
    }

    [Fact]
    public void ThemeIconAssets_ExistAsSquare64Px8BitRgbaPngs()
    {
        foreach (var fileName in new[] { "theme-moon-64.png", "theme-sun-ondark-64.png" })
        {
            var bytes = ReadAsset(fileName);
            Assert.True(bytes.Length > 500, $"{fileName} is implausibly small ({bytes.Length} bytes)");

            var (width, height, bitDepth, colorType) = ParseIhdr(bytes);
            Assert.Equal(64, width);
            Assert.Equal(64, height);
            Assert.Equal(8, bitDepth);
            // Color type 6 = truecolor with alpha: the anti-aliased silhouette channel.
            Assert.Equal(6, colorType);
        }
    }

    [Fact]
    public void SunAsset_IsFlattenedToTheDarkThemeTextColor()
    {
        // The sun renders only on the dark bar; the owner art is a black glyph, so the asset is
        // pre-tinted to #F4EBDD (Set-FlatTint keeps the alpha byte-for-byte). Every opaque pixel
        // must carry that exact tint — a black sun would vanish on the dark bar, the exact
        // defect class this mission closes.
        var rgba = DecodeRgba(ReadAsset("theme-sun-ondark-64.png"));
        int opaque = 0;
        long rSum = 0, gSum = 0, bSum = 0;
        for (int i = 0; i < rgba.Length; i += 4)
        {
            if (rgba[i + 3] <= 16)
            {
                continue;
            }

            opaque++;
            rSum += rgba[i];
            gSum += rgba[i + 1];
            bSum += rgba[i + 2];
        }

        Assert.True(opaque > 0, "sun asset has no visible pixels");
        Assert.Equal(0xF4, (int)Math.Round((double)rSum / opaque));
        Assert.Equal(0xEB, (int)Math.Round((double)gSum / opaque));
        Assert.Equal(0xDD, (int)Math.Round((double)bSum / opaque));
    }

    [Fact]
    public void MoonAsset_KeepsTheOwnerArtUntinted()
    {
        // The moon renders only on the light bar; the owner art is the original black glyph and
        // must stay untouched (no tint, no recolor).
        var rgba = DecodeRgba(ReadAsset("theme-moon-64.png"));
        int opaque = 0;
        long channelSum = 0;
        for (int i = 0; i < rgba.Length; i += 4)
        {
            if (rgba[i + 3] <= 16)
            {
                continue;
            }

            opaque++;
            channelSum += rgba[i] + rgba[i + 1] + rgba[i + 2];
        }

        Assert.True(opaque > 0, "moon asset has no visible pixels");
        var meanPerChannel = (double)channelSum / (opaque * 3);
        Assert.True(meanPerChannel < 24.0, $"moon was recolored: mean channel {meanPerChannel:F1}");
    }

    [Fact]
    public void RegeneratorScript_IsAlphaExactAndThresholdFree()
    {
        var script = File.ReadAllText(
            Path.Combine(RepoRoot(), "scripts", "Update-ThemeIcons.ps1"), Encoding.UTF8);

        // The interpolated resample that preserves the anti-aliased silhouette.
        Assert.Contains("HighQualityBicubic", script, StringComparison.Ordinal);
        // The alpha-byte-preserving flat tint for the sun.
        Assert.Contains("Set-FlatTint", script, StringComparison.Ordinal);
        Assert.Contains("0xF4", script, StringComparison.Ordinal);
        Assert.Contains("0xEB", script, StringComparison.Ordinal);
        Assert.Contains("0xDD", script, StringComparison.Ordinal);
        // The reference art comes from the owner design repo.
        Assert.Contains("kando-test01", script, StringComparison.Ordinal);

        // No threshold step of any kind: that is the ce65f7c defect mechanism, and reintroducing
        // it would silently thin the glyph again. Only operational code is rejected (an alpha
        // comparison against a number); the script's historical comment explaining WHY it is
        // threshold-free mentions the word and must keep being allowed.
        Assert.DoesNotMatch(@"alpha\w*\s*(>|>=)\s*\d|>\s*12[0-8]\b", script);
    }

    [Fact]
    public void ThemeIcons_AreWiredFromAssetsToTheTopBarAtTwentyTwoDip()
    {
        var csproj = File.ReadAllText(
            Path.Combine(RepoRoot(), "src", "Kandoo.App", "Kandoo.App.csproj"), Encoding.UTF8);
        Assert.Contains(@"theme-moon-64.png"" Link=""Resources\Images\theme_moon.png", csproj, StringComparison.Ordinal);
        Assert.Contains(@"theme-sun-ondark-64.png"" Link=""Resources\Images\theme_sun_ondark.png", csproj, StringComparison.Ordinal);

        var topBar = File.ReadAllText(
            Path.Combine(RepoRoot(), "src", "Kandoo.App", "KandooTopBar.cs"), Encoding.UTF8);
        Assert.Contains("theme_moon.png", topBar, StringComparison.Ordinal);
        Assert.Contains("theme_sun_ondark.png", topBar, StringComparison.Ordinal);
        // One shared visual box, aspect ratio preserved.
        Assert.Contains("Aspect.AspectFit", topBar, StringComparison.Ordinal);
        Assert.Contains("WidthRequest = 22", topBar, StringComparison.Ordinal);
        Assert.Contains("HeightRequest = 22", topBar, StringComparison.Ordinal);
    }

    [Fact]
    public void BackTab_M031_IsThemedTabAtLeftCornerOfTitleRow()
    {
        var topBar = File.ReadAllText(
            Path.Combine(RepoRoot(), "src", "Kandoo.App", "KandooTopBar.cs"), Encoding.UTF8);

        // M-031 §1 label + D-4 (PM ruling 2026-12-08, Q-M031-BACK-TAB-DARK-FILL): the tab-shaped
        // back control stays in the page frame at 40 px, but its fill follows the theme —
        // Wax #F5E9C8 in light, #3A3027 in dark — instead of #128's fixed cream.
        Assert.Contains("Text = \"← بازگشت\"", topBar, StringComparison.Ordinal);
        Assert.Contains("FlowDirection = FlowDirection.LeftToRight", topBar, StringComparison.Ordinal);
        Assert.Contains("Color accent = dark ? DarkText : Ink;", topBar, StringComparison.Ordinal);
        Assert.Contains("parts.BackButton.BackgroundColor = dark ? BackTabDarkFill : BackTabLightFill;", topBar, StringComparison.Ordinal);
        Assert.Contains("HeightRequest = 40", topBar, StringComparison.Ordinal);
        Assert.Contains("CornerRadius = 10", topBar, StringComparison.Ordinal);
        Assert.Contains("بازگشت به صفحهٔ قبلی", topBar, StringComparison.Ordinal);
        Assert.DoesNotContain("Text = \"بازگشت ←\"", topBar, StringComparison.Ordinal);

        // Left corner of the container on the title row: the RTL grid's last column; the theme
        // toggle pair shares the column one step inside it, and store pages are reached through
        // their ScrollView.
        Assert.Contains("Grid.SetColumn(moon, 1);", topBar, StringComparison.Ordinal);
        Assert.Contains("Grid.SetColumn(sun, 1);", topBar, StringComparison.Ordinal);
        Assert.Contains("Grid.SetColumn(back, 2);", topBar, StringComparison.Ordinal);
        Assert.Contains("scrollView.Content is View scrolled", topBar, StringComparison.Ordinal);

        // M-031 §2 (this PR) replaces #128's "pushed && !isSectionPage" rule: back exists exactly
        // when the page has a parent — never on Home.
        Assert.Contains("BackButton.IsVisible = !parts.IsHomePage && (pushed || stackCount > 1);", topBar, StringComparison.Ordinal);
    }

    /// <summary>
    /// Minimal pure-BCL PNG decoder for the two 8-bit RGBA assets: inflate the IDAT stream and
    /// undo the per-scanline filters. Only what the contract pins need — no image dependency.
    /// </summary>
    private static byte[] DecodeRgba(byte[] png)
    {
        int offset = 8;
        var idat = new List<byte>();
        int width = 0, height = 0;
        while (offset + 8 <= png.Length)
        {
            int length = (png[offset] << 24) | (png[offset + 1] << 16) | (png[offset + 2] << 8) | png[offset + 3];
            var type = Encoding.ASCII.GetString(png, offset + 4, 4);
            if (type == "IHDR")
            {
                width = (png[offset + 8] << 24) | (png[offset + 9] << 16) | (png[offset + 10] << 8) | png[offset + 11];
                height = (png[offset + 12] << 24) | (png[offset + 13] << 16) | (png[offset + 14] << 8) | png[offset + 15];
            }
            else if (type == "IDAT")
            {
                idat.AddRange(png[(offset + 8)..(offset + 8 + length)]);
            }

            offset += 12 + length; // length + type + data + CRC
        }

        Assert.Equal(6, png[25]); // color type RGBA, asserted by the structural test too
        using var compressed = new MemoryStream(idat.ToArray());
        compressed.Seek(2, SeekOrigin.Begin); // skip the zlib header
        using var inflate = new System.IO.Compression.DeflateStream(compressed, System.IO.Compression.CompressionMode.Decompress);
        using var raw = new MemoryStream();
        inflate.CopyTo(raw);
        var bytes = raw.ToArray();

        int stride = width * 4;
        var result = new byte[width * height * 4];
        var previous = new byte[stride];
        for (int y = 0; y < height; y++)
        {
            int rowStart = y * (stride + 1);
            Assert.True(rowStart + stride < bytes.Length + 1, "IDAT stream shorter than the raster");
            byte filter = bytes[rowStart];
            var row = new byte[stride];
            Array.Copy(bytes, rowStart + 1, row, 0, stride);
            for (int x = 0; x < stride; x++)
            {
                int a = x >= 4 ? row[x - 4] : 0;
                int b = previous[x];
                int c = x >= 4 ? previous[x - 4] : 0;
                row[x] = filter switch
                {
                    0 => row[x],
                    1 => (byte)(row[x] + a),
                    2 => (byte)(row[x] + b),
                    3 => (byte)(row[x] + ((a + b) >> 1)),
                    4 => (byte)(row[x] + Paeth(a, b, c)),
                    _ => throw new InvalidOperationException($"Unknown PNG filter {filter}")
                };
            }

            Array.Copy(row, 0, result, y * stride, stride);
            previous = row;
        }

        return result;
    }

    private static int Paeth(int a, int b, int c)
    {
        int p = a + b - c;
        int pa = Math.Abs(p - a);
        int pb = Math.Abs(p - b);
        int pc = Math.Abs(p - c);
        if (pa <= pb && pa <= pc)
        {
            return a;
        }

        return pb <= pc ? b : c;
    }
}
