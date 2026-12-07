using System.Text;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// Owner defect round (2026-12-03) — automated gates for the three shell/empty-state fixes.
/// (1) The Win11 taskbar hover preview showed "?" for the Persian window caption, so the
///     SHELL identity (title bar caption, taskbar group, hover/ALT-TAB preview) is pinned to
///     the ASCII name "Kandoo" in every place that feeds it. The in-app Persian identity is
///     NOT part of this pin and must stay Persian.
/// (2) Empty-state cards (Products, Customers, Devices, Receivables) must keep their title
///     color theme-owned: the XAML AppThemeBinding (Light=Ink / Dark=DarkText) resolves to
///     the DesignTokens palette, and no code-behind may imperatively overwrite it — an
///     imperative assignment goes stale after a runtime Moon/Sun toggle and painted one
///     theme's color onto the other theme's card (cream on white = 1.18:1).
/// These tests read the real source files so none of the pins can regress silently.
/// </summary>
public sealed class ShellTitleAndEmptyStateThemeTests
{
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

    private static string AppDir => Path.Combine(FindRepoRoot(), "src", "Kandoo.App");

    private static string Read(params string[] parts)
    {
        var path = Path.Combine(AppDir, Path.Combine(parts));
        return File.ReadAllText(path, Encoding.UTF8);
    }

    // ---------- Shell identity pinned to "Kandoo" ----------

    [Fact]
    public void ShellTitle_AppSetsAsciiKandooTitleForSetupAndMainWindow()
    {
        var appCs = Read("App.xaml.cs");

        // db1fd13 consolidated the shell title: CreateWindow runs for every window (Setup and
        // main), so a single unconditional "Kandoo" assignment covers both. Require exactly one.
        Assert.Equal(1, CountOccurrences(appCs, "window.Title = \"Kandoo\";"));

        // The Persian caption may never come back as the shell title (it reached the Win11
        // taskbar hover preview as "?").
        Assert.DoesNotContain("window.Title = \"فاکتور", appCs, StringComparison.Ordinal);
    }

    [Fact]
    public void ShellTitle_WindowChromeSwapSetsAsciiKandooOnWindowAndAppWindow()
    {
        var chrome = Read("Platforms", "Windows", "WindowChrome.cs");

        // The wizard→store swap must set BOTH the MAUI window title and the OS caption.
        Assert.Contains("window.Title = \"Kandoo\";", chrome, StringComparison.Ordinal);
        Assert.Contains("appWindow.Title = \"Kandoo\";", chrome, StringComparison.Ordinal);
        Assert.DoesNotContain("appWindow.Title = \"فاکتور", chrome, StringComparison.Ordinal);
    }

    [Fact]
    public void ShellTitle_CsprojApplicationTitleIsKandooForExeFileDescription()
    {
        var csproj = Read("Kandoo.App.csproj");

        // ApplicationTitle feeds the exe FileDescription — what Win11 shows as the program
        // name for the unpackaged app's taskbar group. Android keeps its own hard-coded
        // Persian label in AndroidManifest.xml and is unaffected.
        Assert.Contains("<ApplicationTitle>Kandoo</ApplicationTitle>", csproj, StringComparison.Ordinal);
        Assert.DoesNotContain("<ApplicationTitle>فاکتور", csproj, StringComparison.Ordinal);
    }

    [Fact]
    public void ShellTitle_InAppPersianIdentityStaysPersian()
    {
        // The pin covers the SHELL only. The in-app naming helper (UI-QUALITY-SPEC §1 page
        // titles) and the Android launcher label keep the Persian brand name.
        var uiHelper = Read("Logic", "UiColorContrast.cs");
        Assert.Contains("\"فاکتور دیجیتال کندو\"", uiHelper, StringComparison.Ordinal);

        var androidManifest = File.ReadAllText(
            Path.Combine(AppDir, "Platforms", "Android", "AndroidManifest.xml"), Encoding.UTF8);
        Assert.Contains("android:label=\"فاکتور دیجیتال کندو\"", androidManifest, StringComparison.Ordinal);
    }

    // ---------- Empty-state title color is theme-owned ----------

    public static TheoryData<string, string> EmptyStateFiles => new()
    {
        // (xaml file, title label x:Name)
        { "ProductsPage.xaml", "EmptyStateTitleLabel" },
        { "CustomersPage.xaml", "EmptyTitleLabel" },
        { "DevicesPage.xaml", "EmptyTitleLabel" },
        { "ReceivablesPage.xaml", "EmptyTitleLabel" },
    };

    [Theory]
    [MemberData(nameof(EmptyStateFiles))]
    public void EmptyState_XamlTitleCarriesThemeOwnedAppThemeBinding(string xamlFile, string titleName)
    {
        var xaml = Read(xamlFile);

        // The binding resolves Light→Ink (#2B1D0E on the white card) and Dark→DarkText
        // (#F4EBDD on the dark card) — readable in both themes and updating on the
        // Moon/Sun toggle because it is a binding, not an imperative color.
        int titleIndex = xaml.IndexOf($"x:Name=\"{titleName}\"", StringComparison.Ordinal);
        Assert.True(titleIndex >= 0, $"{xamlFile} must declare the {titleName} label.");

        int blockEnd = xaml.IndexOf('>', titleIndex);
        Assert.True(blockEnd > 0, $"{xamlFile} {titleName} block must be closed.");
        string labelBlock = xaml[titleIndex..blockEnd];

        Assert.Contains("TextColor=\"{AppThemeBinding Light={StaticResource Ink}, Dark={StaticResource DarkText}}\"",
            labelBlock, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(EmptyStateFiles))]
    public void EmptyState_CodeBehindNeverOverwritesTitleColorImperatively(string xamlFile, string titleName)
    {
        string codeBehind = Read(Path.ChangeExtension(xamlFile, ".xaml.cs"));

        // Every imperative TextColor assignment on the empty-state title (or subtitle) is a
        // regression of the stale-color defect: assert none of the known names reappear.
        Assert.DoesNotContain($"{titleName}.TextColor =", codeBehind, StringComparison.Ordinal);
        Assert.DoesNotContain("EmptyStateTitleLabel.TextColor =", codeBehind, StringComparison.Ordinal);
        Assert.DoesNotContain("EmptyTitleLabel.TextColor =", codeBehind, StringComparison.Ordinal);
        Assert.DoesNotContain("EmptyStateSubtitleLabel.TextColor =", codeBehind, StringComparison.Ordinal);
        Assert.DoesNotContain("EmptySubtitleLabel.TextColor =", codeBehind, StringComparison.Ordinal);
    }

    [Fact]
    public void ContentContainer_M030_CentredMaxWidthsAndMargins()
    {
        // M-030 §4 (PO ruling): content sits in a CENTRED container — 960 px forms/home, 1180 px
        // lists/tables — at least 40 px clear of the sidebar and the window edge, shrinking in
        // narrow windows. Applied centrally by the rail helper.
        var helper = Read(Path.Combine("src", "Kandoo.App", "StoreSidebarHelper.cs"));
        Assert.Contains("FormContentMaxWidth = 960", helper, StringComparison.Ordinal);
        Assert.Contains("ListContentMaxWidth = 1180", helper, StringComparison.Ordinal);
        Assert.Contains("MaximumWidthRequest = maxContentWidth", helper, StringComparison.Ordinal);
        Assert.Contains("HorizontalOptions = LayoutOptions.Center", helper, StringComparison.Ordinal);
        Assert.Contains("pad.Padding.Left < 40 || pad.Padding.Right < 40", helper, StringComparison.Ordinal);
        Assert.Contains("StoreSidebarSection.Home || formLayout ? FormContentMaxWidth : ListContentMaxWidth", helper, StringComparison.Ordinal);
    }

    [Fact]
    public void HomePage_M030_PendingQueueAndQuickActionsAreCards_EmptyPendingIsLogoPlusOneLine()
    {
        // M-030 §4: Home = the «فاکتورهای منتظر تأیید» and «عملیات سریع» cards inside the
        // container; the empty pending state is the logo with one short line.
        var xaml = Read(Path.Combine("src", "Kandoo.App", "MainPage.xaml"));
        var code = Read(Path.Combine("src", "Kandoo.App", "MainPage.xaml.cs"));
        Assert.Contains("Style=\"{StaticResource BoardCardStyle}\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Source=\"kandoo_logo.png\"", xaml, StringComparison.Ordinal);
        Assert.Contains("EmptySubtitleLabel.IsVisible = false;", code, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(EmptyStateFiles))]
    public void EmptyState_NoErrorCardStrokeIsThemeAwareLikeTheUnifiedPattern(string xamlFile, string _)
    {
        string codeBehind = Read(Path.ChangeExtension(xamlFile, ".xaml.cs"));

        // The unified Products/Customers pattern: on the dark theme the idle card stroke is
        // the dark #3D3225 (a light cream border on the dark card is the same one-theme
        // value mistake the title color had).
        Assert.Contains("Color.FromArgb(\"#3D3225\")", codeBehind, StringComparison.Ordinal);
    }

    private static int CountOccurrences(string haystack, string needle)
    {
        int count = 0;
        int index = 0;
        while ((index = haystack.IndexOf(needle, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += needle.Length;
        }

        return count;
    }
}
