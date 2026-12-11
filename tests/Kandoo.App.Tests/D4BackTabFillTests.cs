using System.Text;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// D-4 (PM ruling 2026-12-08, answers Q-M031-BACK-TAB-DARK-FILL): the back tab follows the theme
/// instead of #128's fixed cream — light Wax <c>#F5E9C8</c> with ink text, dark <c>#3A3027</c>
/// with DarkText. The ruling quotes 13.52:1 and 10.89:1; this gate recomputes both from the hex
/// values in <c>KandooTopBar.cs</c>, so a palette drift cannot quietly fall under the 4.5:1 floor.
/// Reads the shipped source, not a restated copy of the numbers.
/// </summary>
public sealed class D4BackTabFillTests
{
    private const string InkHex = "#2B1D0E";
    private const string DarkTextHex = "#F4EBDD";
    private const string LightFillHex = "#F5E9C8";
    private const string DarkFillHex = "#3A3027";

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

    private static string TopBarSource =>
        File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "Kandoo.App", "KandooTopBar.cs"), Encoding.UTF8)
            .Replace("\r\n", "\n");

    [Fact]
    public void BackTabFill_IsThemed_CreamInLight_DeepWaxInDark()
    {
        var source = TopBarSource;

        // The two D-4 fills exist as named constants (not inline literals at the call site).
        Assert.Contains($"private static readonly Color BackTabLightFill = Color.FromArgb(\"{LightFillHex}\");", source, StringComparison.Ordinal);
        Assert.Contains($"private static readonly Color BackTabDarkFill = Color.FromArgb(\"{DarkFillHex}\");", source, StringComparison.Ordinal);

        // The back tab uses the theme pair; the fixed-cream assignment must not come back.
        Assert.Contains("parts.BackButton.BackgroundColor = dark ? BackTabDarkFill : BackTabLightFill;", source, StringComparison.Ordinal);
        Assert.DoesNotContain("parts.BackButton.BackgroundColor = Color.FromArgb(", source, StringComparison.Ordinal);
        Assert.DoesNotContain("BackgroundColor = PageLight", source, StringComparison.Ordinal);
    }

    [Fact]
    public void BackTabLabel_KeepsItsOwnColourPerTheme()
    {
        var source = TopBarSource;

        // Ink on the cream tab, DarkText on the deep-wax tab; the label colour follows the theme.
        Assert.Contains("Color accent = dark ? DarkText : Ink;", source, StringComparison.Ordinal);
        Assert.Contains("parts.BackButton.TextColor = accent;", source, StringComparison.Ordinal);
        Assert.Contains($"private static readonly Color Ink = Color.FromArgb(\"{InkHex}\");", source, StringComparison.Ordinal);
        Assert.Contains($"private static readonly Color DarkText = Color.FromArgb(\"{DarkTextHex}\");", source, StringComparison.Ordinal);
    }

    [Fact]
    public void RuledContrastNumbers_ReproduceFromTheShippedHexValues()
    {
        // D-4's own figures, recomputed: the ruling must stay true of the constants above.
        Assert.Equal(13.52, Contrast(InkHex, LightFillHex), 1);
        Assert.Equal(10.89, Contrast(DarkTextHex, DarkFillHex), 1);

        // And the floor in both themes, with margin.
        Assert.True(Contrast(InkHex, LightFillHex) >= 4.5, "ink on the light tab");
        Assert.True(Contrast(DarkTextHex, DarkFillHex) >= 4.5, "DarkText on the dark tab");
    }

    private static double Contrast(string foreground, string background)
    {
        double first = RelativeLuminance(foreground);
        double second = RelativeLuminance(background);
        double lighter = Math.Max(first, second);
        double darker = Math.Min(first, second);
        return (lighter + 0.05) / (darker + 0.05);
    }

    private static double RelativeLuminance(string hex)
    {
        string value = hex.TrimStart('#');
        double r = Linear(int.Parse(value.Substring(0, 2), System.Globalization.NumberStyles.HexNumber));
        double g = Linear(int.Parse(value.Substring(2, 2), System.Globalization.NumberStyles.HexNumber));
        double b = Linear(int.Parse(value.Substring(4, 2), System.Globalization.NumberStyles.HexNumber));
        return (0.2126 * r) + (0.7152 * g) + (0.0722 * b);
    }

    private static double Linear(int channel)
    {
        double c = channel / 255.0;
        return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }
}
