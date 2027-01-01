namespace Kandoo.App;

/// <summary>
/// PO 2026-12-18 (screens 55-57), 2026-12-29 (69-80) and 2026-12-30 (87-94): every rail page
/// shows one column of the same width, centred. The width comes from the window, not from the
/// scroll view: the scroll view is held open by its own content, so leaving full screen left
/// the column too wide and its boxes ran past the edge.
/// </summary>
internal static class ContentColumnFit
{
    private const double ColumnWidth = 1040;
    private const double WideAreaFrom = 1100;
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
                scroll.SizeChanged += (_, _) => Fit(contentPage, rail, scroll, content);
                contentPage.SizeChanged += (_, _) => Fit(contentPage, rail, scroll, content);
                rail.SizeChanged += (_, _) => Fit(contentPage, rail, scroll, content);
                Fit(contentPage, rail, scroll, content);
            }
        }
        catch (Exception exception)
        {
            // Layout shaping must never break navigation.
            System.Diagnostics.Debug.WriteLine($"ContentColumnFit skipped: {exception.Message}");
        }
    }

    private static void Fit(ContentPage page, View rail, ScrollView scroll, View content)
    {
        double railWidth = rail.IsVisible && rail.Width > 0 ? rail.Width : 0;
        double area = page.Width > railWidth ? page.Width - railWidth : scroll.Width;
        if (double.IsNaN(area) || area <= 0)
        {
            return;
        }

        // One width for every page, whatever the page or the sidebar helper asked for.
        content.MaximumWidthRequest = ColumnWidth;
        content.HorizontalOptions = LayoutOptions.Center;

        double maximum = content.MaximumWidthRequest;
        double available = area >= WideAreaFrom ? area - (2 * Gutter) : area;
        double target = Math.Min(maximum, available);
        if (Math.Abs(content.WidthRequest - target) > 0.5)
        {
            content.WidthRequest = target;
        }
    }
}
