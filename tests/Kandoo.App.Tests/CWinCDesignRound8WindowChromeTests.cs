using System.Text;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// Round-8 owner install-test defect register — automated gates for the C-DESIGN lane
/// (DEF-01 / DEF-02 / DEF-03). The owner could not Minimize/Close ANY window (DEF-01), the
/// window opened ill-proportioned with the title bar off the top edge and was once launched
/// half-cut (DEF-02), and Persian text shipped without a packaged font, so it fell back to a
/// system font that does not join Persian glyphs (DEF-03). These tests pin the structural
/// fixes so none of them regress silently.
/// </summary>
public sealed class CWinCDesignRound8WindowChromeTests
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

    // ---------- DEF-01: OS-standard, always-visible caption buttons ----------

    [Fact]
    public void Def01_WindowChrome_NoCustomTitleBarOrCaptionButtons()
    {
        var chrome = File.ReadAllText(
            Path.Combine(AppDir, "Platforms", "Windows", "WindowChrome.cs"), Encoding.UTF8);

        // No WinUI title-bar customization path may return: it is what rendered ZERO caption
        // buttons on the owner's machine. The OS owns the caption row.
        Assert.DoesNotContain("AppWindowTitleBar", chrome, StringComparison.Ordinal);
        Assert.DoesNotContain("ExtendsContentIntoTitleBar", chrome, StringComparison.Ordinal);
        Assert.DoesNotContain("SetCaptionButton", chrome, StringComparison.Ordinal);
        Assert.DoesNotContain("CaptionButtonColor", chrome, StringComparison.Ordinal);

        // The LTR window (so the OS places caption buttons on the right) stays in place.
        var appCs = File.ReadAllText(Path.Combine(AppDir, "App.xaml.cs"), Encoding.UTF8);
        Assert.Contains("window.FlowDirection = FlowDirection.LeftToRight;", appCs, StringComparison.Ordinal);
    }

    [Fact]
    public void Def01_WindowChrome_PresenterAllowsMinimizeMaximizeResize()
    {
        var chrome = File.ReadAllText(
            Path.Combine(AppDir, "Platforms", "Windows", "WindowChrome.cs"), Encoding.UTF8);

        // OverlappedPresenter must leave all three caption behaviors enabled on BOTH the
        // launch path and the setup -> main swap; a disabled one hides its OS caption button.
        Assert.Contains("presenter.IsResizable = true;", chrome, StringComparison.Ordinal);
        Assert.Contains("presenter.IsMaximizable = true;", chrome, StringComparison.Ordinal);
        Assert.Contains("presenter.IsMinimizable = true;", chrome, StringComparison.Ordinal);

        // Both call sites (Configure and ApplyMainChrome) must enable them.
        Assert.Equal(2, CountOccurrences(chrome, "presenter.IsMinimizable = true;"));
        Assert.Equal(2, CountOccurrences(chrome, "presenter.IsMaximizable = true;"));
    }

    // ---------- DEF-02: sizing, proportions, DPI, work-area clamp ----------

    [Fact]
    public void Def02_SetupWindow_880x720_Min800x600()
    {
        var chrome = File.ReadAllText(
            Path.Combine(AppDir, "Platforms", "Windows", "WindowChrome.cs"), Encoding.UTF8);
        Assert.Contains("public const int SetupWidthDip = 880;", chrome, StringComparison.Ordinal);
        Assert.Contains("public const int SetupHeightDip = 720;", chrome, StringComparison.Ordinal);

        var appCs = File.ReadAllText(Path.Combine(AppDir, "App.xaml.cs"), Encoding.UTF8);
        Assert.Contains("window.Width = 880;", appCs, StringComparison.Ordinal);
        Assert.Contains("window.Height = 720;", appCs, StringComparison.Ordinal);
        Assert.Contains("window.MinimumWidth = 800;", appCs, StringComparison.Ordinal);
        Assert.Contains("window.MinimumHeight = 600;", appCs, StringComparison.Ordinal);
    }

    [Fact]
    public void Def02_MainWindow_1280x800_Min1100x720()
    {
        var chrome = File.ReadAllText(
            Path.Combine(AppDir, "Platforms", "Windows", "WindowChrome.cs"), Encoding.UTF8);
        Assert.Contains("public const int MainWidthDip = 1280;", chrome, StringComparison.Ordinal);
        Assert.Contains("public const int MainHeightDip = 800;", chrome, StringComparison.Ordinal);

        var appCs = File.ReadAllText(Path.Combine(AppDir, "App.xaml.cs"), Encoding.UTF8);
        Assert.Contains("window.Width = 1280;", appCs, StringComparison.Ordinal);
        Assert.Contains("window.Height = 800;", appCs, StringComparison.Ordinal);
        Assert.Contains("window.MinimumWidth = 1100;", appCs, StringComparison.Ordinal);
        Assert.Contains("window.MinimumHeight = 720;", appCs, StringComparison.Ordinal);
    }

    [Fact]
    public void Def02_WindowChrome_ClampsAndCentersToDisplayWorkArea()
    {
        var chrome = File.ReadAllText(
            Path.Combine(AppDir, "Platforms", "Windows", "WindowChrome.cs"), Encoding.UTF8);

        // Clamp to the CURRENT monitor work area (multi-monitor safe), centered, with a margin —
        // on every launch AND on the setup -> main swap.
        Assert.Contains("DisplayAreaFallback.Primary", chrome, StringComparison.Ordinal);
        Assert.Contains("WorkArea", chrome, StringComparison.Ordinal);
        Assert.Contains("appWindow.Resize(", chrome, StringComparison.Ordinal);
        Assert.Contains("appWindow.Move(", chrome, StringComparison.Ordinal);
        Assert.Contains("RasterizationScale", chrome, StringComparison.Ordinal);

        // The clamp must run on both call sites (Configure + ApplyMainChrome), not just launch.
        Assert.Equal(2, CountOccurrences(chrome, "Place(appWindow, windowId, window);"));

        // The window must never be created wider than the work area minus the margin.
        Assert.Contains("workArea.Width - (2 * Margin)", chrome, StringComparison.Ordinal);
        Assert.Contains("workArea.Height - (2 * Margin)", chrome, StringComparison.Ordinal);
    }

    [Fact]
    public void Def02_ProcessIsPerMonitorV2DpiAware()
    {
        var manifestPath = Path.Combine(AppDir, "Platforms", "Windows", "app.manifest");
        Assert.True(File.Exists(manifestPath), $"Missing Windows app manifest: {manifestPath}");

        var manifest = File.ReadAllText(manifestPath, Encoding.UTF8);
        Assert.Contains("PerMonitorV2", manifest, StringComparison.Ordinal);
        Assert.Contains("<dpiAwareness", manifest, StringComparison.Ordinal);
        Assert.Contains("longPathAware", manifest, StringComparison.Ordinal);

        var csproj = File.ReadAllText(Path.Combine(AppDir, "Kandoo.App.csproj"), Encoding.UTF8);
        Assert.Contains("ApplicationManifest", csproj, StringComparison.Ordinal);
        Assert.Contains("Platforms\\Windows\\app.manifest", csproj, StringComparison.Ordinal);
    }

    [Fact]
    public void Def02_WindowFrameIsPersistedButAlwaysClampedBackIntoTheWorkArea()
    {
        // PO executive order 2026-12-01 (§2): window size + position are PERSISTED across
        // runs, but the restored frame is ALWAYS clamped into the CURRENT monitor work area.
        // The old "never remember bounds" contract (round 8) is superseded by the PO order.
        var chrome = File.ReadAllText(
            Path.Combine(AppDir, "Platforms", "Windows", "WindowChrome.cs"), Encoding.UTF8);

        // Persistence exists, via the app frame key in MAUI Preferences.
        Assert.Contains("kandoo.window.frame", chrome, StringComparison.Ordinal);
        Assert.Contains("Preferences.Default", chrome, StringComparison.Ordinal);

        // The restore path goes through the clamp every time — a frame saved on a monitor or
        // scale that no longer exists lands fully on-screen or is reset to a centered default.
        Assert.Contains("ClampFrameIntoWorkArea", chrome, StringComparison.Ordinal);
        Assert.Contains("DisplayAreaFallback.Primary", chrome, StringComparison.Ordinal);
        Assert.Contains("WorkArea", chrome, StringComparison.Ordinal);

        // The half-cut launch stays impossible: restore re-clamps BOTH size and position.
        Assert.Contains("workArea.Width - (2 * Margin)", chrome, StringComparison.Ordinal);
        Assert.Contains("workArea.Height - (2 * Margin)", chrome, StringComparison.Ordinal);

        // A maximized window is stored as a flag only, never as full-work-area bounds.
        Assert.Contains("OverlappedPresenterState.Maximized", chrome, StringComparison.Ordinal);
    }

    [Fact]
    public void Def02_TrueWindowsLevelMinimumSizeIsEnforcedWithWM_GETMINMAXINFO()
    {
        // PO executive order 2026-12-01 (§2): the minimum size is a true Windows-level floor,
        // not just MAUI MinimumWidth/MinimumHeight hints.
        var chrome = File.ReadAllText(
            Path.Combine(AppDir, "Platforms", "Windows", "WindowChrome.cs"), Encoding.UTF8);

        Assert.Contains("WM_GETMINMAXINFO", chrome, StringComparison.Ordinal);
        Assert.Contains("SetWindowSubclass", chrome, StringComparison.Ordinal);
        Assert.Contains("ptMinTrackSize", chrome, StringComparison.Ordinal);
        Assert.Contains("MINMAXINFO", chrome, StringComparison.Ordinal);
        Assert.Contains("MainMinWidthDip = 1100", chrome, StringComparison.Ordinal);
        Assert.Contains("MainMinHeightDip = 720", chrome, StringComparison.Ordinal);
        Assert.Contains("SetupMinWidthDip = 800", chrome, StringComparison.Ordinal);
        Assert.Contains("SetupMinHeightDip = 600", chrome, StringComparison.Ordinal);
    }

    // ---------- DEF-03: Persian font stack actually packaged ----------

    [Fact]
    public void Def03_VazirmatnFacesArePackagedAsMauiFont()
    {
        var csproj = File.ReadAllText(Path.Combine(AppDir, "Kandoo.App.csproj"), Encoding.UTF8);
        Assert.Contains("<MauiFont Include=\"Resources\\Fonts\\Vazirmatn-Regular.ttf\" />", csproj, StringComparison.Ordinal);
        Assert.Contains("<MauiFont Include=\"Resources\\Fonts\\Vazirmatn-Bold.ttf\" />", csproj, StringComparison.Ordinal);

        foreach (var face in new[] { "Vazirmatn-Regular.ttf", "Vazirmatn-Bold.ttf" })
        {
            var path = Path.Combine(AppDir, "Resources", "Fonts", face);
            Assert.True(File.Exists(path), $"Missing embedded font: {path}");
            Assert.True(new FileInfo(path).Length > 100_000, $"Embedded font suspiciously small: {path}");
        }

        var program = File.ReadAllText(Path.Combine(AppDir, "MauiProgram.cs"), Encoding.UTF8);
        Assert.Contains("fonts.AddFont(\"Vazirmatn-Regular.ttf\", \"Vazirmatn\");", program, StringComparison.Ordinal);
        Assert.Contains("fonts.AddFont(\"Vazirmatn-Bold.ttf\", \"Vazirmatn-Bold\");", program, StringComparison.Ordinal);
    }

    [Fact]
    public void Def03_DesignTokensReferenceVazirmatnAndPagesUseTokens()
    {
        var tokens = File.ReadAllText(
            Path.Combine(AppDir, "Resources", "DesignTokens.xaml"), Encoding.UTF8);
        Assert.Contains("<x:String x:Key=\"FontFamilyRegular\">Vazirmatn</x:String>", tokens, StringComparison.Ordinal);
        Assert.Contains("<x:String x:Key=\"FontFamilyBold\">Vazirmatn-Bold</x:String>", tokens, StringComparison.Ordinal);

        // No XAML page may hardcode a font family; every reference goes through the tokens.
        foreach (var xaml in Directory.EnumerateFiles(AppDir, "*.xaml", SearchOption.TopDirectoryOnly))
        {
            var raw = File.ReadAllText(xaml, Encoding.UTF8);
            Assert.DoesNotContain("FontFamily=\"Vazirmatn", raw, StringComparison.Ordinal);
            Assert.DoesNotContain("FontFamily=\"Tahoma", raw, StringComparison.Ordinal);
            Assert.DoesNotContain("FontFamily=\"Arial", raw, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Def03_TypographyHierarchyTokensAreStable()
    {
        // Consistent size hierarchy (DesignTokens): 12 / 16 / 20 / 28. DEF-03 asked for one
        // stack with a consistent hierarchy — the tokens are the contract the pages consume.
        var tokens = File.ReadAllText(
            Path.Combine(AppDir, "Resources", "DesignTokens.xaml"), Encoding.UTF8);
        Assert.Contains("x:Key=\"FontSizeCaption\"", tokens, StringComparison.Ordinal);
        Assert.Contains("x:Key=\"FontSizeBody\"", tokens, StringComparison.Ordinal);
    }

    // ---------- DEF-08 (folded into DEF-03 pass): copy consistency ----------

    [Fact]
    public void Def08_ConfirmationWordUsesCanonicalHamzaSpelling()
    {
        // The app standardized on تأیید (with U+0654 ARABIC HAMZA ABOVE). The short forms
        // without the hamza were drift; keep them out.
        foreach (var file in Directory.EnumerateFiles(AppDir, "*.*", SearchOption.TopDirectoryOnly)
                     .Where(f => f.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase)
                              || f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)))
        {
            var raw = File.ReadAllText(file, Encoding.UTF8);
            Assert.DoesNotContain("تایید", raw, StringComparison.Ordinal);
        }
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
