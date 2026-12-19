namespace Kandoo.App;

/// <summary>
/// PO 2026-12-18 (screens 55-57): the centred content column of the rail pages changed width from
/// page to page. <c>StoreSidebarHelper.ApplyContentContainer</c> sets <c>MaximumWidthRequest</c>
/// (960 forms/home, 1180 lists) and <c>HorizontalOptions = Center</c>, but a centred layout is
/// sized to its CONTENT: a page with long paragraphs (Devices) stretched to the maximum, a page
/// with short content became a thin strip. The ruling is a column of one fixed width per page
/// kind, so this helper turns the maximum into the real width: the column is always
/// min(maximum, width of the content area), centred, whatever the page holds.
/// Applied once for every page from <see cref="KandooNavigation"/>; a safe no-op for pages that
/// do not have the standard [rail | ScrollView] grid (Android, dialogs, the setup wizard).
/// </summary>
internal static class ContentColumnFit
{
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
        double maximum = content.MaximumWidthRequest;
        double available = scroll.Width;
        if (double.IsNaN(maximum) || double.IsInfinity(maximum) || maximum <= 0 ||
            double.IsNaN(available) || available <= 0)
        {
            return;
        }

        double target = Math.Min(maximum, available);
        if (Math.Abs(content.WidthRequest - target) > 0.5)
        {
            content.WidthRequest = target;
        }
    }
}
