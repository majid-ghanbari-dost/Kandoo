using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// Gate for the C-WIN-B light/dark screenshot evidence plan
/// (<c>tools/screenshots/cwinb-screens.json</c> + <c>Capture-CWinBScreens.ps1</c>).
/// </summary>
/// <remarks>
/// <para>
/// PM-017 asks for real app screenshots per screen per theme, and the C-96 acceptance rule makes
/// an artifact the only acceptable form of that claim. The capture itself needs a Windows host
/// (this repository's CI app job runs on <c>windows-latest</c>, agent sandboxes do not), so what
/// can be verified on every CI run is that the plan still points at reality: every owned screen is
/// listed, every board it is compared to exists, the screen is dark-themed (or the dark pass would
/// be a photograph of the light theme), and every reach label the script clicks still exists in the
/// app sources.
/// </para>
/// <para>
/// If a label or a board is renamed, this test fails and the capture would otherwise have failed
/// silently at 03:00 on a Windows runner with an artifact nobody can download.
/// </para>
/// </remarks>
public sealed class CWinBScreenshotPlanTests
{
    private const string PlanRelativePath = "tools/screenshots/cwinb-screens.json";
    private const string ScriptRelativePath = "tools/screenshots/Capture-CWinBScreens.ps1";
    private const string AppRelativePath = "src/Kandoo.App";

    [Fact]
    public void Plan_ListsEveryOwnedScreenWithBothThemesAndRealBoards()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(PlanRelativePath)));
        var root = document.RootElement;

        Assert.Equal(1, root.GetProperty("version").GetInt32());
        Assert.Equal(new[] { "light", "dark" }, root.GetProperty("themes").EnumerateArray().Select(t => t.GetString() ?? string.Empty).ToArray());
        Assert.Equal("Kandoo.App.exe", root.GetProperty("exeName").GetString());

        var screens = root.GetProperty("screens").EnumerateArray().ToList();
        Assert.Equal(10, screens.Count);

        var ids = new List<string>();
        var pages = new List<string>();

        foreach (var screen in screens)
        {
            var id = screen.GetProperty("id").GetString()!;
            var page = screen.GetProperty("page").GetString()!;
            ids.Add(id);
            pages.Add(page);

            // The screen this plan photographs must be one of the dark-themed C-WIN-B pages.
            var pageFile = P31VectorReplayTests.FindRepositoryFile(Path.Combine(AppRelativePath, page));
            var xaml = File.ReadAllText(pageFile);
            Assert.Contains("Source=\"StoreTheme.xaml\"", xaml, StringComparison.Ordinal);

            var boards = screen.GetProperty("boards").EnumerateArray().Select(b => b.GetString()!).ToList();
            Assert.NotEmpty(boards);
            foreach (var board in boards)
            {
                Assert.True(
                    File.Exists(P31VectorReplayTests.FindRepositoryFile(Path.Combine("docs", "design", board))),
                    $"{id} is compared against a board that does not exist: docs/design/{board}");
            }

            // A 'start' screen is the page the app opens by itself (the dashboard): it has no reach
            // steps, but it must say how the launched process is put on it.
            var isStart = screen.TryGetProperty("start", out var startFlag) && startFlag.ValueKind == JsonValueKind.True;
            if (isStart)
            {
                Assert.Empty(screen.GetProperty("reach").EnumerateArray());
                var env = screen.GetProperty("env");
                Assert.Equal("dashboard", env.GetProperty("KANDOO_START_PAGE").GetString());
            }
            else
            {
                Assert.NotEmpty(screen.GetProperty("reach").EnumerateArray());
            }
        }

        Assert.Equal(ids.Count, ids.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(pages.Count, pages.Distinct(StringComparer.Ordinal).Count());

        // The plan and the dark-mode gate must agree on the screen set.
        foreach (var expected in new[]
                 {
                     "ProductsPage.xaml", "ProductEditorPage.xaml", "CustomersPage.xaml", "ReturnsPage.xaml",
                     "SettingsPage.xaml", "DevicesPage.xaml", "StatesPage.xaml", "AccountingPage.xaml", "ReceivablesPage.xaml",
                     "MainPage.xaml"
                 })
        {
            Assert.Contains(expected, pages);
        }
    }

    [Fact]
    public void Plan_ReachLabelsStillExistInTheAppSources()
    {
        var appDirectory = Path.GetDirectoryName(
            P31VectorReplayTests.FindRepositoryFile(Path.Combine(AppRelativePath, "MainPage.xaml")))!;
        var xamlHaystack = string.Join(
            "\n",
            Directory.EnumerateFiles(appDirectory, "*.xaml", SearchOption.AllDirectories)
                .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
                .Select(File.ReadAllText));
        var sidebarSource = File.ReadAllText(
            P31VectorReplayTests.FindRepositoryFile(Path.Combine(AppRelativePath, "StoreSidebarHelper.cs")));

        using var document = JsonDocument.Parse(File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(PlanRelativePath)));
        var checkedLabels = 0;

        foreach (var screen in document.RootElement.GetProperty("screens").EnumerateArray())
        {
            foreach (var step in screen.GetProperty("reach").EnumerateArray().Select(s => s.GetString()!))
            {
                var separator = step.IndexOf(':', StringComparison.Ordinal);
                Assert.True(separator > 0, $"reach step '{step}' must read <kind>:<label>.");
                var kind = step[..separator];
                var label = step[(separator + 1)..];

                Assert.True(
                    kind is "sidebar" or "main" or "button",
                    $"reach step '{step}' uses an unknown kind '{kind}'.");

                var exists = kind switch
                {
                    "sidebar" => sidebarSource.Contains($"\"{label}\"", StringComparison.Ordinal),
                    _ => xamlHaystack.Contains($"Text=\"{label}\"", StringComparison.Ordinal)
                };

                Assert.True(exists, $"{screen.GetProperty("id").GetString()}: the capture clicks '{label}', which no longer exists in the app ({kind}).");
                checkedLabels++;
            }
        }

        Assert.True(checkedLabels >= 9, $"only {checkedLabels} reach labels were checked");

        // The start screen must name the harness hook the app actually honours, so a CI machine that
        // has never completed setup can still photograph the dashboard.
        var app = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(Path.Combine(AppRelativePath, "App.xaml.cs")));
        Assert.Contains("KANDOO_START_PAGE", app, StringComparison.Ordinal);
    }

    [Fact]
    public void CaptureScript_DrivesTheRealThemeAndNeverFakesACapture()
    {
        var script = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(ScriptRelativePath));

        // It must actually flip the OS app theme (the app follows the platform theme)...
        Assert.Contains("AppsUseLightTheme", script, StringComparison.Ordinal);
        Assert.Contains("ImmersiveColorSet", script, StringComparison.Ordinal);

        // ...read the effective theme back, so a failed flip is visible in the manifest...
        Assert.Contains("'unknown'", script, StringComparison.Ordinal);

        // ...screenshot the real window bounds rather than a fixed rectangle...
        Assert.Contains("GetWindowRect", script, StringComparison.Ordinal);
        Assert.Contains("CopyFromScreen", script, StringComparison.Ordinal);

        // ...and record an unreachable screen honestly instead of writing a misleading PNG.
        Assert.Contains("SCREEN_NOT_REACHED", script, StringComparison.Ordinal);
        Assert.Contains("status        = 'NOT_REACHED'", script, StringComparison.Ordinal);
        Assert.Contains("IDENTICAL_FRAMES", script, StringComparison.Ordinal);
        Assert.DoesNotContain("New-Item -ItemType Directory", script.Substring(script.IndexOf("foreach ($theme in $Themes)", StringComparison.Ordinal)));
    }

    [Fact]
    public void Plan_WritesIntoTheOfficialDesignEvidenceLayout()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(PlanRelativePath)));
        var root = document.RootElement;

        // C-PLAT's manifest (tools/ci/design-boards/board_manifest.py) finalizes a screen as
        // "captured" only when `<out>/screens/<page name without 'Page.xaml'>-<theme>.png` exists.
        // Landing anywhere else would make this evidence invisible to the gate that consumes it.
        Assert.Equal("screens", root.GetProperty("artifactSubdirectory").GetString());

        var manifestScript = File.ReadAllText(
            P31VectorReplayTests.FindRepositoryFile("tools/ci/design-boards/board_manifest.py"));
        Assert.Contains("Page\\.xaml$", manifestScript, StringComparison.Ordinal);

        foreach (var screen in root.GetProperty("screens").EnumerateArray())
        {
            var id = screen.GetProperty("id").GetString()!;
            var page = screen.GetProperty("page").GetString()!;
            Assert.Equal(id + "Page.xaml", page); // _slug(): page file minus "Page.xaml"
        }

        var captureScript = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(ScriptRelativePath));
        Assert.Contains("-{1}.png", captureScript, StringComparison.Ordinal);
        Assert.Contains("artifacts/design-evidence", captureScript, StringComparison.Ordinal);
    }

    [Fact]
    public void CaptureScript_ScreenIdsMatchTheirFileNames()
    {
        var script = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(ScriptRelativePath));
        Assert.Contains("$screen.id, $effectiveTheme", script, StringComparison.Ordinal);
        Assert.Contains("cwinb-screens-manifest.json", script, StringComparison.Ordinal);

        using var document = JsonDocument.Parse(File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(PlanRelativePath)));
        foreach (var screen in document.RootElement.GetProperty("screens").EnumerateArray())
        {
            var id = screen.GetProperty("id").GetString()!;
            Assert.Matches(new Regex("^[A-Za-z][A-Za-z0-9]*$"), id);
        }
    }
}
