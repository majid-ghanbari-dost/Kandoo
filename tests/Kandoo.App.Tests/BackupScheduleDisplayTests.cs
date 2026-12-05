using System.Xml.Linq;
using Kandoo.App;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// DEF-05 corrective mission (owner img 13, kando-test01/تصاویر): the backup-schedule
/// dropdown must never be empty or unreadable.
///
/// Owner acceptance criteria pinned here:
/// 1. entering the backup settings shows the current value inside the closed box
///    (saved choice, else the «روزانه» default);
/// 2. after choosing «روزانه» or «هفتگی» and closing the menu, the text stays in the box
///    and is readable in BOTH themes;
/// 3. after leaving and re-entering, the last saved choice is still in the box;
/// 4. the Windows WinUI ComboBox reset that erased the constructor-time selection is
///    guarded by a re-assert, so the value renders on screen.
/// The pure mapping and the wiring are tested here; the visible result is proven by the
/// real CI screenshots (Capture-SetupScreens.ps1: closed daily, closed weekly, re-entry).
/// </summary>
public sealed class BackupScheduleDisplayTests
{
    [Theory]
    [InlineData("daily", 0)]
    [InlineData("weekly", 1)]
    [InlineData(null, 0)]
    [InlineData("", 0)]
    [InlineData("hourly", 0)]
    [InlineData("روزانه", 0)] // never confuse display text with the stored code
    public void ResolveIndex_MapsSavedCodeToThePickerItemOrder(string? saved, int expected)
        => Assert.Equal(expected, BackupScheduleOptions.ResolveIndex(saved));

    [Theory]
    [InlineData(0, "daily")]
    [InlineData(1, "weekly")]
    public void ToScheduleCode_PersistsExactlyWhatTheBoxShowed(int index, string expected)
        => Assert.Equal(expected, BackupScheduleOptions.ToScheduleCode(index));

    /// <summary>Criterion 3: the saved choice survives leaving and re-entering —
    /// hydration goes through the real SetupConfigurationStore file round-trip.</summary>
    [Fact]
    public void SavedChoice_HydratesBackIntoThePickerIndexAfterReentry()
    {
        var folder = Path.Combine(Path.GetTempPath(), "kandoo-schedule-" + Guid.NewGuid());
        try
        {
            var store = new SetupConfigurationStore(folder);
            store.Save(SetupConfiguration.Create("فروشگاه آزمایشی", "مدیر آزمایشی", "09123456789",
                Path.Combine(folder, "backups"), BackupScheduleOptions.Weekly));
            Assert.Equal(1, BackupScheduleOptions.ResolveIndex(store.Load()?.BackupSchedule));

            store.Save(store.Load()! with { BackupSchedule = BackupScheduleOptions.Daily });
            Assert.Equal(0, BackupScheduleOptions.ResolveIndex(store.Load()?.BackupSchedule));

            // A corrupt store must fall back to the visible default, never to an empty box.
            File.WriteAllText(Path.Combine(folder, SetupConfigurationStore.FileName), "not json");
            Assert.Equal(0, BackupScheduleOptions.ResolveIndex(store.Load()?.BackupSchedule));
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>Criteria 1+2: the box ships with both options in the documented order and
    /// keeps readable text in light AND dark themes (theme tokens on the Picker itself).</summary>
    [Fact]
    public void SchedulePicker_OffersBothOptionsAndThemedReadableText()
    {
        var document = XDocument.Load(FindWizardXaml());
        XNamespace x = "http://schemas.microsoft.com/winfx/2009/xaml";
        // namespace-agnostic LocalName match: the Picker lives in the MAUI default
        // xmlns, and Descendants("Picker") with no namespace would never match it.
        var picker = document.Descendants()
            .Single(e => e.Name.LocalName == "Picker"
                         && (string?)e.Attribute(x + "Name") == "BackupSchedulePicker");

        var items = picker.Descendants(x + "String").Select(item => item.Value).ToList();
        Assert.Equal(new[] { "روزانه", "هفتگی" }, items); // index 0 / index 1 order

        var textColor = (string?)picker.Attribute("TextColor") ?? string.Empty;
        Assert.Contains("Ink", textColor);        // light theme body text
        Assert.Contains("DarkText", textColor);   // dark theme body text
        var titleColor = (string?)picker.Attribute("TitleColor") ?? string.Empty;
        Assert.Contains("Muted", titleColor);     // light placeholder
        Assert.Contains("DarkMuted", titleColor); // dark placeholder
    }

    /// <summary>Criterion 4 (the img-13 root cause): the constructor selection alone is
    /// erased by the Windows handler reset, so the re-assert wiring must exist and must
    /// run at Loaded and at every step-3 entry, hydrated from the saved configuration.</summary>
    [Fact]
    public void CodeBehind_ReassertsTheSelectionOnLoadAndStep3Entry()
    {
        var code = File.ReadAllText(FindWizardCodeBehind());
        Assert.Contains("BackupScheduleOptions.ResolveIndex(_configurationStore.Load()?.BackupSchedule)", code);
        Assert.Contains("BackupSchedulePicker.SelectedIndexChanged", code);
        Assert.Contains("BackupSchedulePicker.Loaded", code);
        Assert.Contains("ApplyBackupScheduleSelection()", code);
        // step-3 entry re-asserts the selection before the box can be seen
        Assert.Matches(@"private void AdvanceToStep3\(\)[\s\S]{0,160}ApplyBackupScheduleSelection\(\)", code);
    }

    private static string FindWizardXaml() =>
        P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/SetupWizardPage.xaml");

    private static string FindWizardCodeBehind() =>
        P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/SetupWizardPage.xaml.cs");
}
