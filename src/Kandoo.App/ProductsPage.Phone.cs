#if ANDROID
namespace Kandoo.App;

/// <summary>
/// PO 2026-12-29: the product table has seven fixed desktop columns, so on a phone the Windows
/// products could not be read or edited. On the phone each row becomes a card: the name, then
/// the values in two columns, then the edit and delete buttons. The column titles are hidden.
/// </summary>
public partial class ProductsPage
{
    private const int TableColumns = 7;
    private bool _phoneCardsWatched;

    protected override void OnHandlerChanged()
    {
        base.OnHandlerChanged();
        if (_phoneCardsWatched)
        {
            return;
        }

        _phoneCardsWatched = true;
        DescendantAdded += (_, args) =>
        {
            if (args.Element is Grid grid)
            {
                ShowAsCard(grid);
            }
        };
        ShowExistingAsCards(this);
    }

    private static void ShowExistingAsCards(IVisualTreeElement element)
    {
        foreach (var child in element.GetVisualChildren().ToList())
        {
            ShowExistingAsCards(child);
        }

        if (element is Grid grid)
        {
            ShowAsCard(grid);
        }
    }

    private static void ShowAsCard(Grid grid)
    {
        if (grid.ColumnDefinitions.Count != TableColumns)
        {
            return;
        }

        var cells = grid.Children.OfType<View>()
            .Select(view => (view, column: Grid.GetColumn(view)))
            .ToList();
        if (cells.Count == 0)
        {
            return;
        }

        if (cells.All(cell => cell.view is Label))
        {
            // The title row of the table.
            grid.IsVisible = false;
            return;
        }

        grid.ColumnDefinitions.Clear();
        grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        grid.RowDefinitions.Clear();
        for (int row = 0; row < 4; row++)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        }

        grid.RowSpacing = 8;
        foreach (var (view, column) in cells)
        {
            var (row, side, span) = column switch
            {
                1 => (0, 0, 2),
                0 => (1, 0, 1),
                2 => (1, 1, 1),
                3 => (2, 0, 1),
                4 => (2, 1, 1),
                5 => (3, 0, 1),
                _ => (3, 1, 1),
            };
            Grid.SetRow(view, row);
            Grid.SetColumn(view, side);
            Grid.SetColumnSpan(view, span);

            // Without the title row each number needs its own name.
            var caption = column switch
            {
                0 => "کد: ",
                2 => "بارکد: ",
                3 => "قیمت: ",
                4 => "موجودی: ",
                _ => null,
            };
            if (caption is not null && view is Label { Text: { } text } label)
            {
                label.Text = caption + text;
            }
        }
    }
}
#endif
