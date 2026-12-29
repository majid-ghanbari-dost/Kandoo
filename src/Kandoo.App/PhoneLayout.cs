#if ANDROID
namespace Kandoo.App;

/// <summary>
/// PO 2026-12-29 (screens 18-22): the invoice, product and customer pages were laid out for a
/// desktop window. On a phone their fixed columns collapsed the input fields, overlapped the
/// invoice line and cut buttons off. This reshapes those pages: form rows are stacked, header
/// and button rows wrap. Each reshaped container no longer matches, so re-running is safe.
/// </summary>
internal static class PhoneLayout
{
    public static void Apply(Page? page)
    {
        if (page is not ContentPage { Content: IVisualTreeElement content } ||
            page is not (CreateInvoicePage or ProductEditorPage or CustomersPage or ProductsPage))
        {
            return;
        }

        try
        {
            Walk(content);
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine($"PhoneLayout skipped: {exception.Message}");
        }
    }

    private static void Walk(IVisualTreeElement element)
    {
        foreach (var child in element.GetVisualChildren().ToList())
        {
            Walk(child);
        }

        switch (element)
        {
            case Grid grid:
                Reshape(grid);
                break;
            case HorizontalStackLayout row when row.Parent is Layout parent &&
                row.Children.OfType<View>().Count(view => view is Button or RadioButton) >= 2:
                Wrap(row, parent);
                break;
        }
    }

    private static void Reshape(Grid grid)
    {
        var columns = grid.ColumnDefinitions.Select(definition => definition.Width).ToArray();
        var views = grid.Children.OfType<View>()
            .OrderBy(view => Grid.GetRow(view))
            .ThenBy(view => Grid.GetColumn(view))
            .ToList();
        if (views.Count == 0)
        {
            return;
        }

        bool formRow = columns.Length == 5 && columns[0].IsAbsolute && columns[0].Value == 130;
        bool labelled = columns.Length == 2 && columns[0].IsAbsolute && columns[0].Value >= 120;
        bool equalThirds = columns.Length == 3 && columns.All(width => width.IsStar);
        bool header = columns.Length >= 4 && columns[0].IsStar && columns.Skip(1).All(width => width.IsAuto);

        if (formRow && views.Count == 1)
        {
            Columns(grid, GridLength.Star);
            Place(views[0], 0, 0);
        }
        else if (formRow && columns[2].IsAuto)
        {
            // Group / subgroup: each picker with its own button on a line.
            var cells = views.Select(view => (view, column: Grid.GetColumn(view))).ToList();
            Columns(grid, GridLength.Star, GridLength.Auto);
            Rows(grid, 3);
            foreach (var (view, column) in cells)
            {
                switch (column)
                {
                    case 0: Place(view, 0, 0, 2); break;
                    case 1: Place(view, 1, 0); break;
                    case 2: Place(view, 1, 1); break;
                    case 3: Place(view, 2, 0); break;
                    default: Place(view, 2, 1); break;
                }
            }
        }
        else if (formRow)
        {
            // Label, then the input with its + and -, then the required/optional note.
            var cells = views.Select(view => (view, column: Grid.GetColumn(view))).ToList();
            Columns(grid, GridLength.Star, new GridLength(44), new GridLength(44));
            Rows(grid, 3);
            foreach (var (view, column) in cells)
            {
                switch (column)
                {
                    case 0: Place(view, 0, 0, 3); break;
                    case 1: Place(view, 1, 0); break;
                    case 2: Place(view, 1, 1); break;
                    case 3: Place(view, 1, 2); break;
                    default: Place(view, 2, 0, 3); break;
                }
            }
        }
        else if (labelled || equalThirds)
        {
            Columns(grid, GridLength.Star);
            Rows(grid, views.Count);
            for (int index = 0; index < views.Count; index++)
            {
                Place(views[index], index, 0);
            }
        }
        else if (header)
        {
            var buttons = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
            foreach (var view in views.Skip(1))
            {
                grid.Children.Remove(view);
                view.Margin = new Thickness(4);
                buttons.Children.Add(view);
            }

            Columns(grid, GridLength.Star);
            Rows(grid, 2);
            Place(views[0], 0, 0);
            grid.Children.Add(buttons);
            Place(buttons, 1, 0);
        }
    }

    private static void Wrap(HorizontalStackLayout row, Layout parent)
    {
        int index = parent.Children.IndexOf(row);
        if (index < 0)
        {
            return;
        }

        var flex = new FlexLayout
        {
            Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap,
            AlignItems = Microsoft.Maui.Layouts.FlexAlignItems.Center,
            IsVisible = row.IsVisible
        };
        foreach (var view in row.Children.OfType<View>().ToList())
        {
            row.Children.Remove(view);
            view.Margin = new Thickness(4);
            if (view is Label)
            {
                // A sentence takes its own line instead of being cut off beside the buttons.
                FlexLayout.SetBasis(view, new Microsoft.Maui.Layouts.FlexBasis(1, true));
            }

            flex.Children.Add(view);
        }

        Grid.SetRow(flex, Grid.GetRow(row));
        Grid.SetColumn(flex, Grid.GetColumn(row));
        parent.Children.RemoveAt(index);
        parent.Children.Insert(index, flex);
    }

    private static void Columns(Grid grid, params GridLength[] widths)
    {
        grid.ColumnDefinitions.Clear();
        foreach (var width in widths)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition(width));
        }
    }

    private static void Rows(Grid grid, int count)
    {
        grid.RowDefinitions.Clear();
        for (int index = 0; index < count; index++)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        }

        grid.RowSpacing = 6;
    }

    private static void Place(View view, int row, int column, int span = 1)
    {
        Grid.SetRow(view, row);
        Grid.SetColumn(view, column);
        Grid.SetColumnSpan(view, span);
    }
}
#endif
