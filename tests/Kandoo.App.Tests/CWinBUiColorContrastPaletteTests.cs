using Kandoo.App;
using Xunit;

namespace Kandoo.App.Tests;

public sealed class CWinBUiColorContrastPaletteTests
{
    [Fact]
    public void UiColorContrast_LightAndDarkPalettes_MeetWcagThresholdsAndBrandLogoResolves()
    {
        Assert.InRange(UiColorContrast.ComputeContrastRatio("#FFFFFF", "#000000"), 20.99, 21.01);
        Assert.Equal("کالاها — فاکتور دیجیتال کندو", UiColorContrast.FormatWindowTitle("کالاها"));
        Assert.Equal("کالاها — فاکتور دیجیتال کندو", UiColorContrast.FormatWindowTitle("کالاها — فاکتور دیجیتال کندو"));
        Assert.Equal("فاکتور دیجیتال کندو", UiColorContrast.FormatWindowTitle(" "));

        foreach (var palette in new[] { UiThemePalette.Light, UiThemePalette.Dark })
        {
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.PrimaryTextHex, palette.PageBackgroundHex) >= 4.5);
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.PrimaryTextHex, palette.CardBackgroundHex) >= 4.5);
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.PrimaryTextHex, palette.WaxSurfaceHex) >= 4.5);
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.PrimaryTextHex, palette.ReadonlyInputBackgroundHex) >= 4.5);
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.MutedTextHex, palette.PageBackgroundHex) >= 4.5);
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.MutedTextHex, palette.CardBackgroundHex) >= 4.5);
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.MutedTextHex, palette.WaxSurfaceHex) >= 4.5);
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.MutedTextHex, palette.TableHeaderBackgroundHex) >= 4.5);
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.SecondaryMutedTextHex, palette.CardBackgroundHex) >= 4.5);
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.SecondaryMutedTextHex, palette.PageBackgroundHex) >= 4.5);
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.HoneyTextHex, palette.HoneyHex) >= 4.5);
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.GreenBadgeTextHex, palette.GreenBadgeHex) >= 4.5);
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.ReviewBadgeTextHex, palette.ReviewBadgeHex) >= 4.5);
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.GreenInlineTextHex, palette.CardBackgroundHex) >= 4.5);
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.GreenInlineTextHex, palette.PageBackgroundHex) >= 4.5);
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.ReviewInlineTextHex, palette.CardBackgroundHex) >= 4.5);
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.ReviewInlineTextHex, palette.PageBackgroundHex) >= 4.5);
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.TitleBarForegroundHex, palette.TitleBarBackgroundHex) >= 4.5);
            Assert.True(UiColorContrast.ComputeContrastRatio(palette.CheckBoxTintHex, palette.CardBackgroundHex) >= 3.0);
        }

        // Honey #F2A900 on white fails 3:1 (1.97:1) — pin this so CheckBox never regresses to Honey on white.
        Assert.True(UiColorContrast.ComputeContrastRatio("#F2A900", "#FFFFFF") < 3.0);

        var repoFile = P31VectorReplayTests.FindRepositoryFile("assets/brand/kandoo-logo-128.png");
        var resolved = UiColorContrast.TryResolveBrandLogoPath(Path.GetDirectoryName(repoFile));
        Assert.NotNull(resolved);
        Assert.True(File.Exists(resolved));
    }
}
