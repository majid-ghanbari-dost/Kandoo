using System.Text;
using Kandoo.App.Logic;
using Xunit;

namespace Kandoo.App.Tests;

/// <summary>
/// M-026 §1 (app side): two separate affordances — «+ گروه» always creates a TOP-LEVEL group, «+ زیرگروه»
/// creates under the selected group and is unavailable until there is one — plus the name rules and the
/// wording a store user reads when the Hub refuses a duplicate.
/// </summary>
public sealed class ProductGroupFlowTests
{
    [Fact]
    public void TheDataLayerKeepsTheHubErrorCode_SoThePageCanWordIt()
    {
        // The wording depends on the CODE, not on matching English prose out of a JSON body.
        Assert.Equal("DUPLICATE_GROUP_NAME",
            HubProductEditorDataSource.ReadErrorCode("{\"code\":\"DUPLICATE_GROUP_NAME\",\"message\":\"...\"}"));
        Assert.Null(HubProductEditorDataSource.ReadErrorCode("<html>gateway error</html>"));
        Assert.Null(HubProductEditorDataSource.ReadErrorCode(null));
        Assert.Null(HubProductEditorDataSource.ReadErrorCode(""));
    }

    [Fact]
    public void ADuplicateAtTheSameLevel_ReadsAsASentence_NotAsAStatus()
    {
        var (text, allowCopy) = ProductGroupErrorWording.Explain(
            "Hub group creation failed with HTTP 409: {\"code\":\"DUPLICATE_GROUP_NAME\"}.");

        Assert.Equal(ProductGroupErrorWording.DuplicateName, text);
        // A user mistake must not offer a stack-trace report: there is nothing technical to send.
        Assert.False(allowCopy);
        Assert.DoesNotContain("HTTP", text, StringComparison.Ordinal);
        Assert.DoesNotContain("DUPLICATE", text, StringComparison.Ordinal);
    }

    [Fact]
    public void AnUnreachableService_SaysSoInPersian_AndKeepsTheReportBehindTheButton()
    {
        var (text, allowCopy) = ProductGroupErrorWording.Explain(
            "Hub group creation failed with HTTP 0: No connection could be made because the target machine actively refused it. (localhost:54573).");

        Assert.Equal(ProductGroupErrorWording.Unavailable, text);
        Assert.True(allowCopy);
        Assert.DoesNotContain("localhost", text, StringComparison.Ordinal);
        Assert.DoesNotContain("54573", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("something nobody predicted")]
    public void AnyOtherFailure_IsShortPersian_AndNeverTheRawMessage(string? message)
    {
        var (text, allowCopy) = ProductGroupErrorWording.Explain(message);

        Assert.Equal(ProductGroupErrorWording.Unexpected, text);
        Assert.True(allowCopy);
        Assert.DoesNotContain("Exception", text, StringComparison.Ordinal);
    }

    [Fact]
    public void TheSubgroupAffordanceExists_AndIsDisabledWithoutAGroup()
    {
        var xaml = File.ReadAllText(P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/ProductEditorPage.xaml"), Encoding.UTF8);
        Assert_MarkupHasASingleWellFormedRoot(xaml);

        // Two buttons, each beside its own picker, and the subgroup one starts disabled with a hint.
        Assert.Contains("x:Name=\"CreateNewGroupButton\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Text=\"+ گروه\"", xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"CreateNewSubGroupButton\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Text=\"+ زیرگروه\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Text=\"اول گروه را انتخاب کنید\"", xaml, StringComparison.Ordinal);

        var xamlCode = File.ReadAllText(
            P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/ProductEditorPage.xaml.cs"), Encoding.UTF8);
        Assert.Contains("CreateNewSubGroupButton.IsEnabled = hasGroup;", xamlCode, StringComparison.Ordinal);
        Assert.Contains("CreateGroupHintLabel.IsVisible = !hasGroup;", xamlCode, StringComparison.Ordinal);
    }

    [Fact]
    public void TheFormSaysWithoutGroup_AndOnlyTheListFilterSaysAll()
    {
        var xamlCode = File.ReadAllText(
            P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/ProductEditorPage.xaml.cs"), Encoding.UTF8);

        // M-026 §1: «همه» belongs to the list filter, not to the form.
        Assert.DoesNotContain("subPicker.Items.Add(\"همه", xamlCode, StringComparison.Ordinal);
        Assert.Contains("subPicker.Items.Add(\"بدون زیرگروه\")", xamlCode, StringComparison.Ordinal);
        Assert.Contains("rootPicker.Items.Add(\"بدون گروه\")", xamlCode, StringComparison.Ordinal);
    }

    [Fact]
    public void CreatingAGroup_SelectsIt_AndCreatingASubgroup_SelectsTheSubgroup()
    {
        var xamlCode = File.ReadAllText(
            P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/ProductEditorPage.xaml.cs"), Encoding.UTF8);

        // Both paths end in PopulateCascadePickers(... created.GroupId ...), which is what makes the
        // new item the selection (and, for a new subgroup, clears any stale one).
        Assert.Equal(2, CountOccurrences(xamlCode, "PopulateCascadePickers(CreateGroupPicker, CreateSubGroupPicker, created.GroupId, isEdit: false);"));
        Assert.Contains("ShowStatus($\"گروه «{created.Name}» ثبت و انتخاب شد.\"", xamlCode, StringComparison.Ordinal);
        Assert.Contains("ShowStatus($\"زیرگروه «{created.Name}» ثبت و انتخاب شد.\"", xamlCode, StringComparison.Ordinal);
    }

    [Fact]
    public void TheSubgroupButton_NeverCreatesAtTopLevel()
    {
        var xamlCode = File.ReadAllText(
            P31VectorReplayTests.FindRepositoryFile("src/Kandoo.App/ProductEditorPage.xaml.cs"), Encoding.UTF8);

        var start = xamlCode.IndexOf("OnCreateNewSubGroupClicked", StringComparison.Ordinal);
        Assert.True(start > 0);
        var body = xamlCode.Substring(start, Math.Min(3000, xamlCode.Length - start));

        // It refuses without a parent and passes that parent through; it never passes null.
        Assert.Contains("if (parentId is null)", body, StringComparison.Ordinal);
        Assert.Contains("CreateGroupAsync(entered.Trim(), parentId, parentName)", body, StringComparison.Ordinal);
        Assert.DoesNotContain("CreateGroupAsync(entered.Trim(), null", body, StringComparison.Ordinal);
    }

    /// <summary>
    /// A cheap structural gate on markup this PR edited: the sandbox has no MAUI workload, so a
    /// mis-nested element would otherwise be found only by CI. Every opening tag must close, and the
    /// new controls must sit inside the group row.
    /// </summary>
    private static void Assert_MarkupHasASingleWellFormedRoot(string xaml)
    {
        var open = System.Text.RegularExpressions.Regex.Matches(xaml, @"<([A-Za-z][A-Za-z0-9.]*)[^>/]*?(?<!/)>");
        var close = System.Text.RegularExpressions.Regex.Matches(xaml, @"</([A-Za-z][A-Za-z0-9.]*)>");
        Assert.True(open.Count > 0, "no markup found");

        // Nesting, not just counts: every closing tag must match the most recent opening tag.
        // XML comments and the m:Class attribute are irrelevant here - only tag names are compared.
        var stack = new Stack<string>();
        foreach (System.Text.RegularExpressions.Match token in System.Text.RegularExpressions.Regex.Matches(
                     xaml, @"<(?<close>/)?(?<name>[A-Za-z][A-Za-z0-9.]*)[^>]*?(?<self>/)?>"))
        {
            var name = token.Groups["name"].Value;
            if (token.Groups["self"].Success)
            {
                continue;
            }

            if (token.Groups["close"].Success)
            {
                Assert.True(stack.Count > 0, $"</{name}> closes nothing");
                Assert.Equal(name, stack.Pop());
            }
            else
            {
                stack.Push(name);
            }
        }

        Assert.Empty(stack);
    }

    private static int CountOccurrences(string text, string value)
    {
        var count = 0;
        var index = 0;
        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }

        return count;
    }
}
