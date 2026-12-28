namespace Kandoo.App;

/// <summary>
/// PO 2026-12-18 (screens 55-57) and 2026-12-29 (screens 69-80): every rail page shows one
/// column of the same width, centred, with side gutters. It never follows the page content
/// (a centred layout shrinks or stretches to it) and never stretches edge to edge: the width
/// is min(column, content area minus gutters). Narrow areas (phone) keep the full width.
/// </summary>
internal static class ContentColumnFit
{
    private const double ColumnWidth = 960;
    private const double WideAreaFrom = 720;
    private const double Gutter = 32;

    private static readonly BindableProperty FittedProperty =
        BindableProperty.CreateAttached(
            "KandooContentColumnFitted",
            typeof(bool),
            typeof(ContentColumnFit),
            false);

    public static void Apply(Page? page)
    {
        try
        {
            if (page is not ContentPage contentPage || (bool)contentPage.GetValue(FittedProperty))
            {
                return;
            }

            if (contentPage.FindByName("SidebarHost") is not VerticalStackLayout rail ||
                rail.Parent is not Grid root)
            {
                return;
            }

            foreach (var child in root.Children)
            {
                if (child is not ScrollView scroll ||
                    Grid.GetColumn(scroll) == 0 ||
                    scroll.Content is not View content)
                {
                    continue;
                }

                contentPage.SetValue(FittedProperty, true);
                scroll.SizeChanged += (_, _) => Fit(scroll, content);
                Fit(scroll, content);
            }
        }
        catch (Exception exception)
        {
            // Layout shaping must never break navigation.
            System.Diagnostics.Debug.WriteLine($"ContentColumnFit skipped: {exception.Message}");
        }
    }

    private static void Fit(ScrollView scroll, View content)
    {
        double area = scroll.Width;
        if (double.IsNaN(area) || area <= 0)
        {
            return;
        }

        // A page may ask for a narrower column, never for a wider one.
        double requested = content.MaximumWidthRequest;
        double maximum = double.IsNaN(requested) || requested <= 0 ? ColumnWidth : Math.Min(requested, ColumnWidth);
        double available = area >= WideAreaFrom ? area - (2 * Gutter) : area;

        content.HorizontalOptions = LayoutOptions.Center;
        double target = Math.Min(maximum, available);
        if (Math.Abs(content.WidthRequest - target) > 0.5)
        {
            content.WidthRequest = target;
        }
    }
}
