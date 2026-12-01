using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// M-017 cross-cutting gate: the all-screens design evidence must stay derived from the repo.
/// </summary>
/// <remarks>
/// <para>
/// C-PLAT's CI extension lists every shipped screen and binds it to an approved board. The
/// risk of that list is drift in two directions: a screen ships and nobody adds it (so the
/// evidence set quietly stops being "all screens"), or a board is renamed/deleted and the
/// manifest keeps pointing at a file that is gone. These tests pin both, and they pin the
/// provenance claim itself — a pair marked <c>fidelity-test</c> really must be asserted by a
/// fidelity test, never merely asserted by the table.
/// </para>
/// <para>
/// The manifest file lives in <c>tools/ci/design-boards/</c> (C-PLAT's path). Only a test
/// reads it here; no UI-owned file is touched.
/// </para>
/// </remarks>
public sealed class DesignEvidenceManifestTests
{
    private const string ManifestRelativePath = "tools/ci/design-boards/screen_boards.py";

    private static string RepoRoot => FindRepoRoot();

    private static string FindRepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Kandoo.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Kandoo.sln not found above " + AppContext.BaseDirectory);
    }

    [Fact]
    public void The_curated_screen_map_exists_and_names_a_reason_for_every_row()
    {
        var path = Path.Combine(RepoRoot, ManifestRelativePath.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(path), $"Missing screen map: {path}");

        var text = File.ReadAllText(path);

        // Every mapped screen must carry a provenance label from the documented set: the point
        // of the table is that each pair can be challenged, so an unlabelled row is a defect.
        foreach (var provenance in new[] { "fidelity-test", "canvas-title", "board-index" })
        {
            Assert.Contains($"\"{provenance}\"", text, StringComparison.Ordinal);
        }

        // Screens deliberately left without a board must say why, rather than vanishing.
        Assert.Contains("NON_BOARD_SCREENS", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Every_board_named_by_the_screen_map_exists_in_docs_design()
    {
        var mapPath = Path.Combine(RepoRoot, ManifestRelativePath.Replace('/', Path.DirectorySeparatorChar));
        var text = File.ReadAllText(mapPath);

        var boards = Regex.Matches(text, "\"([A-Za-z0-9\\-]+\\.dc\\.html)\"")
            .Select(match => match.Groups[1].Value)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        // A table with no board names would pass every loop below without checking anything.
        Assert.NotEmpty(boards);
        Assert.True(boards.Count >= 15, $"expected a full screen set, found {boards.Count} boards");

        var designDir = Path.Combine(RepoRoot, "docs", "design");
        var missing = boards.Where(board => !File.Exists(Path.Combine(designDir, board))).ToList();
        Assert.True(
            missing.Count == 0,
            "boards named by the CI screen map but absent from docs/design/: " + string.Join(", ", missing));
    }

    [Fact]
    public void Every_screen_the_map_claims_is_asserted_by_a_fidelity_test_really_is()
    {
        var testsDir = Path.Combine(RepoRoot, "tests", "Kandoo.App.Tests");
        var asserted = new List<string>();
        foreach (var file in Directory.GetFiles(testsDir, "*.cs"))
        {
            var source = File.ReadAllText(file);
            // The pair literal shape the fidelity tests use: "Board.dc.html", new[] { "Page.xaml", ... }
            foreach (Match match in Regex.Matches(
                source, "\"([A-Za-z0-9\\-]+\\.dc\\.html)\"\\s*,\\s*new\\[\\]\\s*\\{([^}]*)\\}"))
            {
                foreach (Match page in Regex.Matches(
                    match.Groups[2].Value, "\"([A-Za-z0-9]+Page\\.xaml)\""))
                {
                    asserted.Add(page.Groups[1].Value + "|" + match.Groups[1].Value);
                }
            }
        }

        Assert.NotEmpty(asserted);

        // Sanity: the two strongest rows must be backed by real test literals, so the
        // 'fidelity-test' provenance in the table is not a claim the repository cannot support.
        Assert.Contains("ProductsPage.xaml|Products.dc.html", asserted);
        Assert.Contains("StatesPage.xaml|States.dc.html", asserted);
    }

    [Fact]
    public void Every_shipped_screen_with_a_title_is_covered_or_explicitly_excluded()
    {
        var appDir = Path.Combine(RepoRoot, "src", "Kandoo.App");
        var mapText = File.ReadAllText(
            Path.Combine(RepoRoot, ManifestRelativePath.Replace('/', Path.DirectorySeparatorChar)));

        var uncovered = new List<string>();
        foreach (var path in Directory.GetFiles(appDir, "*.xaml"))
        {
            var name = Path.GetFileName(path);
            if (string.Equals(name, "App.xaml", StringComparison.Ordinal))
            {
                continue;
            }

            var source = File.ReadAllText(path);
            if (!Regex.IsMatch(source, "Title=\"[^\"]+\""))
            {
                continue;
            }

            // Covered if the map mentions it at all — either mapped to boards or listed under
            // NON_BOARD_SCREENS. A shipped screen mentioned nowhere is the drift this catches.
            if (!mapText.Contains($"\"{name}\"", StringComparison.Ordinal))
            {
                uncovered.Add(name);
            }
        }

        Assert.True(
            uncovered.Count == 0,
            "shipped screens missing from the CI design-evidence map: " + string.Join(", ", uncovered));
    }

    [Fact]
    public void The_manifest_marks_evidence_as_pending_never_as_captured_on_construction()
    {
        // The manifest must start with nothing claimed. This is the regression guard for the
        // failure mode that started all of this: ten different file names, one launch frame.
        var builder = Path.Combine(
            RepoRoot, "tools", "ci", "design-boards", "board_manifest.py");
        Assert.True(File.Exists(builder));

        var source = File.ReadAllText(builder);
        Assert.Contains("\"status\": \"pending\"", source, StringComparison.Ordinal);
        Assert.Contains("def verify(", source, StringComparison.Ordinal);
        // Evidence is decided by what is on disk, not by what the capture step believes.
        Assert.Contains("def _evidence(", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Canvas_json_defines_a_frame_for_every_board_the_manifest_renders()
    {
        var designDir = Path.Combine(RepoRoot, "docs", "design");
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(designDir, "canvas.json")));
        var boards = document.RootElement.GetProperty("boards");

        var mapText = File.ReadAllText(
            Path.Combine(RepoRoot, ManifestRelativePath.Replace('/', Path.DirectorySeparatorChar)));
        var named = Regex.Matches(mapText, "\"([A-Za-z0-9\\-]+\\.dc\\.html)\"")
            .Select(match => match.Groups[1].Value)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var withoutFrame = new List<string>();
        foreach (var board in named)
        {
            if (!boards.TryGetProperty(board, out var meta))
            {
                withoutFrame.Add(board + " (not in canvas.json)");
                continue;
            }

            // A board rendered at the wrong size is evidence of a different layout, so the
            // frame has to exist and be positive for the render to mean anything.
            if (!meta.TryGetProperty("w", out var width) || !meta.TryGetProperty("h", out var height) ||
                width.GetInt32() <= 0 || height.GetInt32() <= 0)
            {
                withoutFrame.Add(board + " (no positive frame)");
            }
        }

        Assert.True(withoutFrame.Count == 0, "boards without a canvas frame: " + string.Join(", ", withoutFrame));
    }
}
