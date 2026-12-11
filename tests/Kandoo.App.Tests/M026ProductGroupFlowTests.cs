using System.Text;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// M-026 §1 (PO ruling + PM refinement, 2026-12-06): the product form has two separate
/// creation buttons — «+ گروه» beside the group field and «+ زیرگروه» beside the subgroup
/// field — «+ گروه» always makes a top-level group, «+ زیرگروه» makes a child of the group
/// selected right now and is dimmed until one is selected, each opens an inline popover with
/// one name field, and the empty choices read «بدون گروه» / «بدون زیرگروه» (the word «همه»
/// belongs to the list filters only).
/// </summary>
public sealed class M026ProductGroupFlowTests
{
    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "src", "Kandoo.App", "Resources", "DesignTokens.xaml")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Could not locate Kandoo repository root from test base directory.");
    }

    private static string AppDir => Path.Combine(FindRepoRoot(), "src", "Kandoo.App");

    private static string EditorXaml() =>
        File.ReadAllText(Path.Combine(AppDir, "ProductEditorPage.xaml"), Encoding.UTF8);

    private static string EditorCodeBehind() =>
        File.ReadAllText(Path.Combine(AppDir, "ProductEditorPage.xaml.cs"), Encoding.UTF8);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void EmptyNameIsRejected(string? name)
    {
        Assert.Equal(ProductGroupNameRules.EmptyMessage, ProductGroupNameRules.Validate(name, Array.Empty<string>()));
    }

    [Fact]
    public void DuplicateAtTheSameLevelIsRejectedAfterArabicLetterNormalisation()
    {
        // «بادكنك» uses the Arabic kaf; «بادکنک» the Persian one. Same name for the operator.
        Assert.True(ProductGroupNameRules.IsDuplicate("بادكنك", new[] { "بادکنک" }));
        Assert.True(ProductGroupNameRules.IsDuplicate("بادکنك", new[] { "بادکنک" }));
        Assert.Equal(
            ProductGroupNameRules.DuplicateMessage,
            ProductGroupNameRules.Validate("بادكنك", new[] { "بادکنک" }));
    }

    [Fact]
    public void DuplicateIsDetectedAcrossArabicYehPersianYehAndDigits()
    {
        Assert.True(ProductGroupNameRules.IsDuplicate("شمع يک", new[] { "شمع یک" }));
        Assert.True(ProductGroupNameRules.IsDuplicate("گروه ۱۲۳", new[] { "گروه 123" }));
        Assert.True(ProductGroupNameRules.IsDuplicate("گروه ١٢٣", new[] { "گروه 123" }));
    }

    [Fact]
    public void TrimmingAndInnerWhitespaceDoNotCreateAFalseDuplicate()
    {
        Assert.True(ProductGroupNameRules.IsDuplicate("  بادکنک  کرومی ", new[] { "بادکنک کرومی" }));
        Assert.False(ProductGroupNameRules.IsDuplicate("بادکنک کرومی", new[] { "بادکنک لاتکس" }));
        Assert.Null(ProductGroupNameRules.Validate("کادویی", new[] { "بادکنک" }));
    }

    [Fact]
    public void TheSameNameIsAllowedAtDifferentLevels()
    {
        // A subgroup may repeat a top-level name; the duplicate check is per level.
        Assert.Null(ProductGroupNameRules.Validate("بادکنک", new[] { "کادویی", "شمع" }));
    }

    [Fact]
    public void FormHasOneButtonBesideEachFieldAndTheSubgroupButtonStartsDisabled()
    {
        var xaml = EditorXaml();

        // Two buttons per form (create and edit), in the right-to-left order the ruling asks for.
        Assert.Contains("x:Name=\"CreateNewGroupButton\"", xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"CreateNewSubgroupButton\"", xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"EditNewGroupButton\"", xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"EditNewSubgroupButton\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Text=\"+ گروه\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Text=\"+ زیرگروه\"", xaml, StringComparison.Ordinal);

        var createRow = xaml[xaml.IndexOf("x:Name=\"CreateGroupRow\"", StringComparison.Ordinal)..];
        createRow = createRow[..createRow.IndexOf("</Grid>", StringComparison.Ordinal)];
        var groupAt = createRow.IndexOf("x:Name=\"CreateGroupPicker\"", StringComparison.Ordinal);
        var groupButtonAt = createRow.IndexOf("x:Name=\"CreateNewGroupButton\"", StringComparison.Ordinal);
        var subAt = createRow.IndexOf("x:Name=\"CreateSubGroupPicker\"", StringComparison.Ordinal);
        var subButtonAt = createRow.IndexOf("x:Name=\"CreateNewSubgroupButton\"", StringComparison.Ordinal);
        Assert.True(groupAt < groupButtonAt, "«+ گروه» must sit beside the group field.");
        Assert.True(groupButtonAt < subAt, "the subgroup field follows the group button.");
        Assert.True(subAt < subButtonAt, "«+ زیرگروه» must sit beside the subgroup field.");

        // Dimmed until a group is selected, with the hint (M-026 §1).
        Assert.Contains("IsEnabled=\"False\"", createRow, StringComparison.Ordinal);
        Assert.Contains("اول گروه را انتخاب کنید", xaml, StringComparison.Ordinal);
        var subButtonElement = createRow[subButtonAt..];
        subButtonElement = subButtonElement[..subButtonElement.IndexOf("/>", StringComparison.Ordinal)];
        Assert.Contains("IsEnabled=\"False\"", subButtonElement, StringComparison.Ordinal);
    }

    [Fact]
    public void EmptyChoicesReadWithoutGroupAndNeverAll()
    {
        var xaml = EditorXaml();
        var codeBehind = EditorCodeBehind();

        Assert.Contains("Title=\"بدون گروه\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Title=\"بدون زیرگروه\"", xaml, StringComparison.Ordinal);
        Assert.Contains("subPicker.Items.Add(\"بدون زیرگروه\")", codeBehind, StringComparison.Ordinal);
        // The form must not offer the list-filter wording.
        Assert.DoesNotContain("همه / بدون زیرگروه", xaml + codeBehind, StringComparison.Ordinal);
        Assert.DoesNotContain("rootPicker.Items.Add(\"همه\")", codeBehind, StringComparison.Ordinal);
    }

    [Fact]
    public void GroupButtonIsAlwaysTopLevelAndSubgroupUsesTheSelectedGroup()
    {
        var codeBehind = EditorCodeBehind();

        Assert.Contains("isSubgroup: false", codeBehind, StringComparison.Ordinal);
        Assert.Contains("isSubgroup: true", codeBehind, StringComparison.Ordinal);
        // The popover takes the parent only for a subgroup.
        Assert.Contains(
            "var parentId = isSubgroup ? GetSelectedRootGroupId(isEdit ? EditGroupPicker : CreateGroupPicker) : null;",
            codeBehind,
            StringComparison.Ordinal);
        // A name field with Enter support and a confirm button.
        Assert.Contains("Completed=\"OnCreateGroupNameCompleted\"", EditorXaml(), StringComparison.Ordinal);
        Assert.Contains("Completed=\"OnEditGroupNameCompleted\"", EditorXaml(), StringComparison.Ordinal);
        Assert.Contains("ProductGroupNameRules.Validate(entry.Text, siblings)", codeBehind, StringComparison.Ordinal);
    }

    [Fact]
    public void M026Section2_FieldLabelsOnTheProductFormAreThemeAware()
    {
        var xaml = EditorXaml();
        var lines = xaml.Replace("\r\n", "\n").Split('\n');

        // The eight labels the owner photographed as unreadable in dark must not use a bare light ink.
        foreach (var line in lines.Where(line => line.Contains("<Label", StringComparison.Ordinal)))
        {
            Assert.DoesNotContain("TextColor=\"{StaticResource Ink}\"", line, StringComparison.Ordinal);
        }

        // The runtime-built custom-field rows must not be a fixed white box any more.
        var codeBehind = EditorCodeBehind();
        Assert.DoesNotContain("BackgroundColor = Colors.White", codeBehind, StringComparison.Ordinal);

        // Main's #128 delivered the shared token accessors; the page must use them instead of
        // keeping a private FieldSurface/FieldText ladder (this lane dropped its copy on rebase).
        Assert.Contains("StoreSidebarHelper.FieldBackground", codeBehind, StringComparison.Ordinal);
        Assert.Contains("StoreSidebarHelper.FieldBorder", codeBehind, StringComparison.Ordinal);
        Assert.DoesNotContain("private static Color FieldSurface", codeBehind, StringComparison.Ordinal);
    }
}
