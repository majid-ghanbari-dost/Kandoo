using Kandoo.App;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// Owner fix order (2026-12-04, image 13 — the backup-schedule dropdown showed the
/// placeholder instead of the selection): the Setup step-3 dropdown must SHOW the
/// selected value in the closed box, keep it after choosing «روزانه»/«هفتگی», re-show
/// the last SAVED value on re-entry, and stay readable in both themes. These gates pin
/// the schedule mapping, the store round-trip, the wizard wiring (no constructor preset;
/// apply on Loaded + on step-3 entry), the theme-aware XAML, and the strict evidence
/// pipeline that produces the acceptance screenshots. The evidence rides the EXISTING
/// CI capture step (the integration token has no workflows permission, so the script's
/// DEFAULT Board mode must carry the schedule pass itself).
/// </summary>
public sealed class SetupBackupScheduleDropdownTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "kandoo-schedule-" + Guid.NewGuid());

    // Fictional identities and a temporary folder only; no backup is created.

    [Fact]
    public void Schedule_Mapping_Pins_Daily_As_Default_And_Weekly_As_Second()
    {
        // null / unknown / daily all map to index 0 («روزانه») — the box is never empty
        // on a fresh or unreadable state; weekly maps to index 1 («هفتگی»).
        Assert.Equal(0, SetupConfiguration.ScheduleIndexOf(null));
        Assert.Equal(0, SetupConfiguration.ScheduleIndexOf("daily"));
        Assert.Equal(0, SetupConfiguration.ScheduleIndexOf("hourly")); // unknown -> daily default
        Assert.Equal(1, SetupConfiguration.ScheduleIndexOf("weekly"));

        Assert.Equal("daily", SetupConfiguration.ScheduleAt(0));
        Assert.Equal("weekly", SetupConfiguration.ScheduleAt(1));
        Assert.Null(SetupConfiguration.ScheduleAt(-1)); // nothing selected -> Create rejects, as before
        Assert.Null(SetupConfiguration.ScheduleAt(2));
    }

    [Fact]
    public void Store_RoundTrips_Each_Schedule_Choice()
    {
        var store = new SetupConfigurationStore(Path.Combine(_root, "app"));
        foreach (var schedule in new[] { "daily", "weekly" })
        {
            var config = SetupConfiguration.Create("Fictional Shop", "Fictional Manager", "09123456789",
                Path.Combine(_root, "backup"), schedule);
            store.Save(config);
            Assert.Equal(schedule, store.Load()?.BackupSchedule);
        }
    }

    [Fact]
    public void Wizard_Source_No_Longer_Presets_The_Picker_In_The_Constructor()
    {
        var code = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(
            "src/Kandoo.App/SetupWizardPage.xaml.cs"));

        // The reported defect (image 13): presetting SelectedIndex while Step3Panel was
        // still invisible left the native box on the placeholder. That line is gone.
        Assert.DoesNotContain("BackupSchedulePicker.SelectedIndex = 0;", code);

        // The selection is applied when the picker control is loaded (items applied by
        // then, so the closed box renders the value)…
        Assert.Contains("BackupSchedulePicker.Loaded += OnBackupSchedulePickerLoaded;", code);
        // …and re-applied every time the backup step becomes visible (re-entry).
        Assert.Contains("ApplySavedBackupSchedule();", code);

        // The restore reads the last SAVED preference through the shared mapping, so a
        // re-entered wizard shows what was saved, not a hard-coded index.
        Assert.Contains("SetupConfiguration.ScheduleIndexOf", code);
        Assert.Contains("_configurationStore.Load()?.BackupSchedule", code);

        // Finishing saves through the same shared mapping (one definition everywhere).
        Assert.Contains("SetupConfiguration.ScheduleAt(BackupSchedulePicker.SelectedIndex)", code);
    }

    [Fact]
    public void Wizard_Xaml_Keeps_The_Picker_Theme_Aware_With_Both_Options()
    {
        var xaml = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(
            "src/Kandoo.App/SetupWizardPage.xaml"));

        Assert.Contains("BackupSchedulePicker", xaml);
        Assert.Contains("روزانه", xaml);
        Assert.Contains("هفتگی", xaml);

        // Readable in BOTH themes: the selected text and the placeholder colour come from
        // the theme-aware tokens (M-016 dark variant), not from fixed light-only hexes.
        Assert.Contains("TextColor=\"{AppThemeBinding Light={StaticResource Ink}, Dark={StaticResource DarkText}}\"", xaml);
        Assert.Contains("TitleColor=\"{AppThemeBinding Light={StaticResource Muted}, Dark={StaticResource DarkMuted}}\"", xaml);
    }

    [Fact]
    public void Capture_Script_Pins_The_Schedule_Evidence_Pipeline()
    {
        var script = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(
            "scripts/Capture-SetupScreens.ps1"));

        // Real app driven by UIA (the PR #100 convention), reading the closed box through
        // SelectionPattern/SelectionItemPattern — not a mock, not a pixel replay.
        Assert.Contains("UIAutomation", script);
        Assert.Contains("SelectionPattern", script);
        Assert.Contains("SelectionItemPattern", script);
        Assert.Contains("ScheduleEvidence", script);

        // The six acceptance frames: daily + weekly + persisted, in both themes — written
        // into the setup-screens folder the existing CI upload step already carries.
        foreach (var frame in new[]
                 {
                     "schedule-light-daily-selected.png",
                     "schedule-light-weekly-selected.png",
                     "schedule-light-persisted-weekly.png",
                     "schedule-dark-daily-selected.png",
                     "schedule-dark-weekly-selected.png",
                     "schedule-dark-persisted-weekly.png",
                 })
            Assert.Contains(frame, script);
        Assert.Contains("(Join-Path $outDir \"schedule-$theme-daily-selected.png\")", script);

        // The persistence proof is a real relaunch of the wizard plus the saved-file check.
        Assert.Contains("KANDOO_FORCE_SETUP", script);
        Assert.Contains("backup_schedule", script);
        Assert.Contains("schedule-evidence.json", script);
        // Strictness: the pass exits non-zero on any failure.
        Assert.Contains("exit 1", script);
    }

    [Fact]
    public void Capture_Script_Runs_The_Schedule_Evidence_In_The_Default_Ci_Invocation()
    {
        var script = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile(
            "scripts/Capture-SetupScreens.ps1"));

        // The CI windows-app step invokes this script WITHOUT -Mode, so the DEFAULT mode
        // must carry the strict schedule pass (the integration token has no workflows
        // permission, so the existing advisory capture step is the vehicle — see the PR
        // description for the denied-workflow-edit constraint).
        Assert.Contains("[string]$Mode = 'Board'", script);
        Assert.Contains("function Invoke-ScheduleEvidencePass {", script);
        Assert.Contains("if ($Mode -eq 'Board') {", script);
        // …BoardOnly stays the legacy board-only escape hatch for a quick board pass…
        Assert.Contains("'BoardOnly'", script);
        // …and failures annotate + fail the step (visible under continue-on-error).
        Assert.Contains("SCHEDULE_EVIDENCE_FAIL", script);
        Assert.Contains("SCHEDULE_EVIDENCE_FRAME", script);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }
}
