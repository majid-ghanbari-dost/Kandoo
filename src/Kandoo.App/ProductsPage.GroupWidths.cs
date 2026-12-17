namespace Kandoo.App;

/// <summary>
/// PO screens 49, 53, 54 (2026-12-16): once something was typed or a group was chosen, the field
/// rows of the group panel measured WIDER than the panel and were clipped on its left edge (the
/// «+ گروه» button and the dropdown arrow vanished). The fields now get an explicit width computed
/// from the page width, so their own text can no longer decide how wide the panel's rows are.
/// </summary>
public partial class ProductsPage
{
    private bool _groupWidthHooked;

    protected override void OnHandlerChanged()
    {
        base.OnHandlerChanged();
        if (_groupWidthHooked)
        {
            return;
        }

        _groupWidthHooked = true;
        // A rebuilt group manager adds a new host to GroupsStack; size it right after it appears.
        GroupsStack.ChildAdded += (_, _) => Dispatcher.Dispatch(ApplyGroupPanelWidths);
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        ApplyGroupPanelWidths();
    }

    /// <summary>Width of the panel's content: body padding (2 x 40), panel padding (2 x 24), scrollbar.</summary>
    private double GroupInnerWidth()
    {
        var available = BodyScroll.Width;
        if (available <= 0)
        {
            return 620;
        }

        return Math.Max(280, Math.Min(1020, available) - 80 - 48 - 20);
    }

    private void ApplyGroupPanelWidths()
    {
        var inner = GroupInnerWidth();
        CreateGroupRow.WidthRequest = inner;
        GroupEditorCard.WidthRequest = inner;
        GroupsCard.WidthRequest = inner;

        // host padding (2 x 16) and the label column (90 + 10 spacing) come off the field width.
        var field = Math.Max(160, inner - 32 - 100);
        foreach (var host in GroupsStack.Children.OfType<VerticalStackLayout>())
        {
            foreach (var row in host.Children.OfType<Grid>())
            {
                foreach (var dropdown in row.Children.OfType<SearchableDropdown>())
                {
                    dropdown.WidthRequest = field;
                }
            }
        }
    }
}
