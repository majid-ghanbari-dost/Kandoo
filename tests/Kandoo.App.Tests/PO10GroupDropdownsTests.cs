using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// PO-10 UI wiring pins (PO test 2026-12-11, screen 46): the group manager is two independent
/// cascading type-ahead dropdowns; choosing a group fills the subgroup list; a chosen group or
/// subgroup can be renamed or deleted and a subgroup can be added. Source-pinned like the other
/// App tests (there is no UI host); the type-ahead rule itself is covered by DropdownFilterTests.
/// </summary>
public sealed class PO10GroupDropdownsTests
{
    private static string Read(string relativePath) =>
        File.ReadAllText(Path.Combine(FindRepoRoot(), relativePath));

    [Fact]
    public void GroupManager_HasTwoIndependentDropdownFields()
    {
        var source = Read("src/Kandoo.App/ProductsPage.xaml.cs");
        Assert.Contains("var groupCombo = new SearchableDropdown", source, StringComparison.Ordinal);
        Assert.Contains("_subgroupCombo = new SearchableDropdown", source, StringComparison.Ordinal);
        Assert.Contains("LabeledRow(\"گروه\", groupCombo)", source, StringComparison.Ordinal);
        Assert.Contains("LabeledRow(\"زیرگروه\", _subgroupCombo)", source, StringComparison.Ordinal);
    }

    [Fact]
    public void ChoosingAGroupFillsTheSubgroupListAndClearsTheSubgroup()
    {
        var source = Read("src/Kandoo.App/ProductsPage.xaml.cs");
        Assert.Contains("_selectedRootId = item?.Id;", source, StringComparison.Ordinal);
        Assert.Contains("_selectedSubId = null;", source, StringComparison.Ordinal);
        Assert.Contains("RefreshSubgroupCombo();", source, StringComparison.Ordinal);
        Assert.Contains("HubProductEditorDataSource.FilterSubGroups(_groups, _selectedRootId)", source, StringComparison.Ordinal);
        Assert.Contains("_subgroupCombo.IsEnabled = false;", source, StringComparison.Ordinal);
    }

    [Fact]
    public void ASelectedGroupOrSubgroupCanBeRenamedAndDeletedAndAGroupGetsASubgroup()
    {
        var source = Read("src/Kandoo.App/ProductsPage.xaml.cs");
        Assert.Contains("SmallButton(\"تغییر نام گروه\", () => BeginGroupRename(root))", source, StringComparison.Ordinal);
        Assert.Contains("SmallButton(\"+ زیرگروه\", () => BeginAddSubgroup(root))", source, StringComparison.Ordinal);
        Assert.Contains("ConfirmDeleteGroupAsync(root, rootProducts, isSubgroup: false)", source, StringComparison.Ordinal);
        Assert.Contains("SmallButton(\"تغییر نام زیرگروه\", () => BeginGroupRename(sub))", source, StringComparison.Ordinal);
        Assert.Contains("ConfirmDeleteGroupAsync(sub, sub.ProductCount, isSubgroup: true)", source, StringComparison.Ordinal);
    }

    [Fact]
    public void TheSelectionSurvivesAReloadByIdAndAVanishedGroupDropsIt()
    {
        var source = Read("src/Kandoo.App/ProductsPage.xaml.cs");
        Assert.Contains("roots.All(root => !string.Equals(root.GroupId, _selectedRootId, StringComparison.Ordinal))", source, StringComparison.Ordinal);
    }

    [Fact]
    public void TheDropdownOpensOnFocusScrollsAndTakesTheFirstMatchOnEnter()
    {
        var source = Read("src/Kandoo.App/SearchableDropdown.cs");
        Assert.Contains("_entry.Focused += ", source, StringComparison.Ordinal);
        Assert.Contains("_entry.TextChanged += OnEntryTextChanged;", source, StringComparison.Ordinal);
        Assert.Contains("_entry.Completed += (_, _) => AcceptTypedText();", source, StringComparison.Ordinal);
        Assert.Contains("_toggle.Clicked += ", source, StringComparison.Ordinal);
        Assert.Contains("new ScrollView { Content = _listStack }", source, StringComparison.Ordinal);
        Assert.Contains("private const double MaxListHeight = 200;", source, StringComparison.Ordinal);
        Assert.Contains("DropdownFilter.Filter(_items, ", source, StringComparison.Ordinal);
        Assert.Contains("SelectionChanged?.Invoke(this, item);", source, StringComparison.Ordinal);
    }

    [Fact]
    public void EditingACommittedChoiceClearsItBeforeFilteringTheNewQuery()
    {
        var source = Read("src/Kandoo.App/SearchableDropdown.cs");
        var handler = source.Split("private void OnEntryTextChanged", StringSplitOptions.None)[1]
            .Split("private void OpenList", StringSplitOptions.None)[0];

        Assert.Contains("if (_selected is not null)", handler, StringComparison.Ordinal);
        Assert.Contains("_selected = null;", handler, StringComparison.Ordinal);
        Assert.Contains("SelectionChanged?.Invoke(this, null);", handler, StringComparison.Ordinal);
        Assert.True(
            handler.IndexOf("SelectionChanged?.Invoke(this, null);", StringComparison.Ordinal) <
            handler.IndexOf("RebuildList(e.NewTextValue);", StringComparison.Ordinal),
            "The committed selection must be cleared before the new query is rendered.");
    }

    [Fact]
    public void TheDropdownColoursAreLightDarkPairsInBothThemes()
    {
        var source = Read("src/Kandoo.App/SearchableDropdown.cs");
        Assert.Contains("_entry.SetAppThemeColor(Entry.TextColorProperty, Ink, DarkText);", source, StringComparison.Ordinal);
        Assert.Contains("button.SetAppThemeColor(Button.TextColorProperty, Ink, DarkText);", source, StringComparison.Ordinal);
        Assert.Contains("SetAppTheme<Brush>(Border.StrokeProperty", source, StringComparison.Ordinal);
    }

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
}
