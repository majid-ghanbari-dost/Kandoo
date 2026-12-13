using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// PO-07 (PO test 2026-12-11, screens 42 and 9): the box that creates a group or a subgroup opened in
/// the far corner of the card because HorizontalOptions=Start is the RIGHT edge in this right-to-left
/// page. It must start where the fields start (right margin = label column + column gap) and stay
/// inside the card, in both the create and the edit form. Source-pinned like the other App tests.
/// </summary>
public sealed class PO07GroupPopoverPlacementTests
{
    private static string Xaml() =>
        File.ReadAllText(Path.Combine(FindRepoRoot(), "src/Kandoo.App/ProductEditorPage.xaml"));

    [Fact]
    public void CreateForm_GroupPopoverStartsUnderTheFieldsNotUnderTheLabel()
    {
        var xaml = Xaml();
        var start = xaml.IndexOf("x:Name=\"CreateGroupPopover\"", StringComparison.Ordinal);
        Assert.True(start > 0, "CreateGroupPopover not found");
        var element = xaml.Substring(start, 700);
        Assert.Contains("Margin=\"0,0,140,0\"", element, StringComparison.Ordinal);
        Assert.Contains("MaximumWidthRequest=\"460\"", element, StringComparison.Ordinal);
    }

    [Fact]
    public void EditForm_GroupPopoverStartsUnderTheFieldsNotUnderTheLabel()
    {
        var xaml = Xaml();
        var start = xaml.IndexOf("x:Name=\"EditGroupPopover\"", StringComparison.Ordinal);
        Assert.True(start > 0, "EditGroupPopover not found");
        var element = xaml.Substring(start, 700);
        Assert.Contains("Margin=\"0,0,200,0\"", element, StringComparison.Ordinal);
        Assert.Contains("MaximumWidthRequest=\"460\"", element, StringComparison.Ordinal);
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
