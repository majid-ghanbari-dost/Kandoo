namespace Kandoo.App;

/// <summary>
/// PO 2026-12-01 Stage-2 C-DESIGN §4/§6 — the one shared top bar every page carries:
///   [RTL row: «بازگشت» (only while the page is pushed, with real history back)
///    … spacer … Moon/Sun theme toggle at the far end — same position, same behavior everywhere]
/// Shared page chrome. The back action is intentionally a high-contrast rounded control,
/// while theme glyphs use native text rendering rather than overlapping raster-like boxes.
/// The bar re-tints immediately when the user changes theme.
/// </summary>
internal static class KandooTopBar
{
    private static readonly BindableProperty AttachedProperty =
        BindableProperty.CreateAttached(
            "KandooTopBarAttached",
            typeof(bool),
            typeof(KandooTopBar),
            false);

    private static readonly BindableProperty PartsProperty =
        BindableProperty.CreateAttached(
            "KandooTopBarParts",
            typeof(BarParts),
            typeof(KandooTopBar),
            null);

    private static readonly List<WeakReference<ContentPage>> AttachedPages = new();

    private static readonly Color Ink = Color.FromArgb("#2B1D0E");
    private static readonly Color PageLight = Color.FromArgb("#FFF8E7");
    private static readonly Color PageDark = Color.FromArgb("#2A221C");
    private static readonly Color DividerLight = Color.FromArgb("#F0E4C2");
    private static readonly Color DividerDark = Color.FromArgb("#3D3225");

    /// <param name="confirmLeave">
    /// Optional leave guard (M-031 §2 unsaved-changes rule): when set, the back control
    /// asks it first and pops only on <c>true</c>. Default <c>null</c> keeps the plain
    /// history behavior for every page that does not opt in.
    /// </param>
    public static void Attach(ContentPage page, bool isSectionPage = false, Func<Task<bool>>? confirmLeave = null)
    {
        ArgumentNullException.ThrowIfNull(page);
        if (page.Content is null)
        {
            return; // caller handles modal/dialog chrome
        }

        if ((bool)page.GetValue(AttachedProperty))
        {
            return;
        }

        NavigationPage.SetHasNavigationBar(page, false);
        View original = (View)page.Content;
        page.Content = null; // detach before re-parenting
        page.SetValue(AttachedProperty, true);

        var bar = BuildTopBar(page, original, isSectionPage, confirmLeave, out BarParts parts, out bool integrated);
        page.SetValue(PartsProperty, parts);

        if (integrated)
        {
            // The back action and theme switch now sit on the same row as the page title.
            page.Content = original;
        }
        else
        {
            var root = new Grid
            {
                RowDefinitions =
                {
                    new RowDefinition(GridLength.Auto),
                    new RowDefinition(GridLength.Star)
                },
                FlowDirection = FlowDirection.RightToLeft
            };
            root.Children.Add(bar);
            Grid.SetRow(original, 1);
            root.Children.Add(original);
            page.Content = root;
        }

        AttachedPages.Add(new WeakReference<ContentPage>(page));
        page.Appearing += (_, _) => Update(page);
        Update(page);
    }

    /// <summary>Re-tints every attached bar — called by KandooTheme after a switch.</summary>
    public static void RefreshAll()
    {
        for (int i = AttachedPages.Count - 1; i >= 0; i--)
        {
            if (!AttachedPages[i].TryGetTarget(out var page))
            {
                AttachedPages.RemoveAt(i);
                continue;
            }

            Update(page);
        }
    }

    private sealed class BarParts
    {
        public required Button BackButton { get; init; }
        public required Border MoonButton { get; init; }
        public required Border SunButton { get; init; }
        public required Image MoonGlyph { get; init; }
        public required Image SunGlyph { get; init; }
        public required BoxView Divider { get; init; }
        public required Grid BarGrid { get; init; }
        public required bool IsSectionPage { get; init; }
    }

    private static void Update(ContentPage page)
    {
        if (page.GetValue(PartsProperty) is not BarParts parts)
        {
            return;
        }

        bool dark = KandooTheme.Current() == AppTheme.Dark;
        bool pushed = false;
        try
        {
            pushed = (page.Navigation?.NavigationStack?.Count ?? 0) > 1
                || (page.Navigation?.ModalStack?.Count ?? 0) > 0;
        }
        catch
        {
            pushed = false;
        }

        // Parent-based back (M-031 §2, PO ruling 2026-12-07; replaces M-030 §3): the tab is
        // visible on every pushed page — sub-pages return to their parent, top-level sidebar
        // pages return to Home — and hidden only on Home. The earlier history-based pop (the
        // incident this guard replaced) no longer exists: parent-based back never pops to an
        // arbitrary previous page. The cream tab keeps its fixed PO-chosen scheme in both
        // themes (ink on cream = 15.44:1).
        parts.BackButton.IsVisible = pushed;
        parts.MoonButton.IsVisible = !dark;
        parts.SunButton.IsVisible = dark;
        parts.MoonButton.BackgroundColor = dark ? Color.FromArgb("#3A3027") : Color.FromArgb("#F5E9C8");
        parts.SunButton.BackgroundColor = dark ? Color.FromArgb("#3A3027") : Color.FromArgb("#F5E9C8");
        parts.MoonButton.Stroke = dark ? Color.FromArgb("#6C5A45") : Color.FromArgb("#C9B88E");
        parts.SunButton.Stroke = dark ? Color.FromArgb("#6C5A45") : Color.FromArgb("#C9B88E");

        parts.BarGrid.BackgroundColor = dark ? PageDark : PageLight;
        parts.Divider.Color = dark ? DividerDark : DividerLight;
    }

    private static View BuildTopBar(ContentPage page, View original, bool isSectionPage, Func<Task<bool>>? confirmLeave, out BarParts parts, out bool integrated)
    {
        // M-031 §1 (PO ruling, replaces M-030 §3): the back control is a tab-shaped button INSIDE
        // the page frame — cream fill (theme-invariant, the PO's chosen look), ink label at
        // 15.44:1, 40 px high, rounded tab shape. The arrow points LEFT beside the text (the PO
        // chose the left direction); in the RTL string the ← renders left of «بازگشت».
        var back = new Button
        {
            Text = "بازگشت ←",
            FontFamily = "Vazirmatn",
            FontSize = 15,
            FontAttributes = FontAttributes.Bold,
            TextColor = Ink,
            BackgroundColor = PageLight,
            BorderColor = Color.FromArgb("#C9B88E"),
            Padding = new Thickness(16, 6),
            HeightRequest = 40,
            MinimumWidthRequest = 104,
            CornerRadius = 10,
            BorderWidth = 1,
            HorizontalOptions = LayoutOptions.Start,
            VerticalOptions = LayoutOptions.Center
        };
        back.Clicked += async (_, _) =>
        {
            try
            {
                if (confirmLeave is not null && !await confirmLeave())
                {
                    return; // M-031 §2: the guard declined the leave (e.g. unsaved changes)
                }

                int modalCount = page.Navigation?.ModalStack?.Count ?? 0;
                int stackCount = page.Navigation?.NavigationStack?.Count ?? 0;
                if (modalCount > 0)
                {
                    await page.Navigation.PopModalAsync();
                }
                else if (stackCount > 1)
                {
                    await page.Navigation.PopAsync();
                }
            }
            catch (Exception exception)
            {
                System.Diagnostics.Debug.WriteLine($"KandooTopBar back failed: {exception.Message}");
                AppCrashReports.Log?.Error("KandooTopBar", "back navigation failed", exception);
            }
        };
        SemanticProperties.SetDescription(back, "بازگشت به صفحهٔ قبلی");

        // PO 2026-12-03: the theme icons are the owner-supplied reference art
        // (kando-test01 «تصاویر/moon.png» and «تصاویر/sun.png»), prepared at 64 px in
        // assets/brand (aspect ratio preserved, one shared visual box). The moon shows on
        // the light bar, so the original dark glyph is used as-is; the sun shows on the
        // dark bar, so its asset is pre-tinted to the dark-theme text color (#F4EBDD) —
        // the same shape, recolored only for legibility.
        var moonHost = new Image
        {
            Source = ImageSource.FromFile("theme_moon.png"),
            WidthRequest = 22,
            HeightRequest = 22,
            Aspect = Aspect.AspectFit,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center
        };
        var sunHost = new Image
        {
            Source = ImageSource.FromFile("theme_sun_ondark.png"),
            WidthRequest = 22,
            HeightRequest = 22,
            Aspect = Aspect.AspectFit,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center
        };

        SemanticProperties.SetDescription(moonHost, "رفتن به تم تاریک");
        var moon = BuildIconButton("رفتن به تم تاریک", () => KandooTheme.Set(AppTheme.Dark), moonHost);
        SemanticProperties.SetDescription(sunHost, "بازگشت به تم روشن");
        var sun = BuildIconButton("بازگشت به تم روشن", () => KandooTheme.Set(AppTheme.Light), sunHost);

        var bar = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto)
            },
            Padding = new Thickness(10, 2),
            ColumnSpacing = 6,
            HeightRequest = 46,
            FlowDirection = FlowDirection.RightToLeft
        };

        integrated = TryPlaceControlsBesidePageTitle(original, back, moon, sun);
        if (!integrated)
        {
            bar.Children.Add(back);
            bar.Children.Add(moon);
            bar.Children.Add(sun);
            Grid.SetColumn(moon, 2);
            Grid.SetColumn(sun, 2);
        }

        var divider = new BoxView { HeightRequest = 1, VerticalOptions = LayoutOptions.End };

        var container = new Grid();
        container.Children.Add(bar);
        container.Children.Add(divider);

        parts = new BarParts
        {
            BackButton = back,
            MoonButton = moon,
            SunButton = sun,
            MoonGlyph = moonHost,
            SunGlyph = sunHost,
            Divider = divider,
            BarGrid = bar,
            IsSectionPage = isSectionPage
        };
        return container;
    }

    private static bool TryPlaceControlsBesidePageTitle(View root, Button back, Border moon, Border sun)
    {
        if (root is Layout layout)
        {
            for (int i = 0; i < layout.Children.Count; i++)
            {
                if (layout.Children[i] is Label title && title.FontSize >= 26)
                {
                    // M-031 §1: columns are RTL — col 0 is the RIGHT edge. The back tab lives at
                    // the LEFT corner of the content container on the title row, so it takes the
                    // LAST (leftmost) column; the theme toggle pair sits one step inside it.
                    var header = new Grid
                    {
                        ColumnDefinitions =
                        {
                            new ColumnDefinition(GridLength.Star),
                            new ColumnDefinition(GridLength.Auto),
                            new ColumnDefinition(GridLength.Auto),
                            new ColumnDefinition(GridLength.Auto)
                        },
                        ColumnSpacing = 12,
                        FlowDirection = FlowDirection.RightToLeft,
                        HorizontalOptions = LayoutOptions.Fill,
                        VerticalOptions = LayoutOptions.Center
                    };

                    int parentColumn = Grid.GetColumn(title);
                    int parentRow = Grid.GetRow(title);
                    int parentColumnSpan = Grid.GetColumnSpan(title);
                    int parentRowSpan = Grid.GetRowSpan(title);
                    layout.Children.RemoveAt(i);
                    title.HorizontalOptions = LayoutOptions.End;
                    title.VerticalOptions = LayoutOptions.Center;
                    Grid.SetColumn(title, 0);
                    Grid.SetColumn(moon, 1);
                    Grid.SetColumn(sun, 2);
                    Grid.SetColumn(back, 3);
                    header.Children.Add(title);
                    header.Children.Add(back);
                    header.Children.Add(moon);
                    header.Children.Add(sun);

                    if (layout is Grid)
                    {
                        Grid.SetColumn(header, parentColumn);
                        Grid.SetRow(header, parentRow);
                        Grid.SetColumnSpan(header, parentColumnSpan);
                        Grid.SetRowSpan(header, parentRowSpan);
                    }

                    layout.Children.Insert(i, header);
                    return true;
                }

                if (layout.Children[i] is View child &&
                    TryPlaceControlsBesidePageTitle(child, back, moon, sun))
                {
                    return true;
                }
            }
        }

        if (root is ContentView contentView && contentView.Content is View content)
        {
            return TryPlaceControlsBesidePageTitle(content, back, moon, sun);
        }

        // Store pages keep their content (and the page title) inside a ScrollView; the title row
        // is in there, so the integration must descend one more level.
        if (root is ScrollView scrollView && scrollView.Content is View scrolled)
        {
            return TryPlaceControlsBesidePageTitle(scrolled, back, moon, sun);
        }

        return false;
    }

    private static Border BuildIconButton(string description, Action onClick, View icon)
    {
        var border = new Border
        {
            BackgroundColor = Color.FromArgb("#F5E9C8"),
            Stroke = Color.FromArgb("#C9B88E"),
            StrokeThickness = 1,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(10) },
            Padding = new Thickness(4),
            WidthRequest = 40,
            HeightRequest = 40,
            HorizontalOptions = LayoutOptions.End,
            VerticalOptions = LayoutOptions.Center,
            Content = icon
        };
        SemanticProperties.SetDescription(border, description);
        var recognizer = new TapGestureRecognizer();
        recognizer.Tapped += (_, _) =>
        {
            onClick();
            // The re-tint (bar transparency) races an in-flight navigation pop and can leave
            // pushed MAUI pages unpainted ("black page" frames). Defer it until the pop settles.
            Microsoft.Maui.Controls.Application.Current?.Dispatcher.DispatchDelayed(
                TimeSpan.FromMilliseconds(350),
                RefreshAll);
        };
        border.GestureRecognizers.Add(recognizer);
        return border;
    }
}
