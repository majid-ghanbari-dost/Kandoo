namespace Kandoo.App;

/// <summary>
/// PO 2026-12-01 Stage-2 C-DESIGN §4/§6 — the one shared top bar every page carries:
///   [RTL row: «بازگشت» (only while the page is pushed, with real history back)
///    … spacer … Moon/Sun theme toggle at the far end — same position, same behavior everywhere]
/// Code-built and injected on top of the page content so it behaves identically on every screen.
/// KandooNavigation attaches it for roots; StoreSidebarHelper attaches it for rail pages; the
/// remaining pages attach it in their constructors. Attach is idempotent. Bars re-tint live when
/// the theme changes. Icons are built from basic shapes only (Ellipse/BoxView) so the layout
/// compiles on every MAUI target without extra APIs.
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
    private static readonly Color DarkText = Color.FromArgb("#F4EBDD");
    private static readonly Color MutedDeep = Color.FromArgb("#5A4630");
    private static readonly Color DarkMuted = Color.FromArgb("#B9AC93");
    private static readonly Color PageLight = Color.FromArgb("#FFF8E7");
    private static readonly Color PageDark = Color.FromArgb("#2A221C");
    private static readonly Color DividerLight = Color.FromArgb("#F0E4C2");
    private static readonly Color DividerDark = Color.FromArgb("#3D3225");

    public static void Attach(ContentPage page)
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

        var bar = BuildTopBar(page, out BarParts parts);
        page.SetValue(PartsProperty, parts);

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
        public required BoxView MoonDisk { get; init; }
        public required BoxView MoonBite { get; init; }
        public required BoxView SunCore { get; init; }
        public required BoxView[] SunRays { get; init; } = Array.Empty<BoxView>();
        public required BoxView Divider { get; init; }
        public required Grid BarGrid { get; init; }
    }

    private static void Update(ContentPage page)
    {
        if (page.GetValue(PartsProperty) is not BarParts parts)
        {
            return;
        }

        bool dark = KandooTheme.Current() == AppTheme.Dark;
        Color accent = dark ? DarkText : Ink;
        Color muted = dark ? DarkMuted : MutedDeep;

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

        parts.BackButton.IsVisible = pushed;
        parts.BackButton.TextColor = muted;
        parts.MoonButton.IsVisible = !dark;
        parts.SunButton.IsVisible = dark;

        parts.MoonDisk.Color = accent;
        parts.MoonBite.Color = dark ? PageDark : PageLight;
        parts.SunCore.Color = accent;
        foreach (var ray in parts.SunRays)
        {
            ray.Color = accent;
        }

        parts.BarGrid.BackgroundColor = dark ? PageDark : PageLight;
        parts.Divider.Color = dark ? DividerDark : DividerLight;
    }

    private static View BuildTopBar(ContentPage page, out BarParts parts)
    {
        var back = new Button
        {
            Text = "بازگشت",
            FontFamily = "Vazirmatn",
            FontSize = 15,
            FontAttributes = FontAttributes.Bold,
            BackgroundColor = Colors.Transparent,
            BorderWidth = 0,
            Padding = new Thickness(10, 6),
            MinimumHeightRequest = 40,
            MinimumWidthRequest = 40,
            CornerRadius = 8,
            HorizontalOptions = LayoutOptions.Start,
            VerticalOptions = LayoutOptions.Center
        };
        back.Clicked += async (_, _) =>
        {
            try
            {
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

        // Moon crescent (accent disk with a bite carved in the bar background).
        var moonHost = new Grid { WidthRequest = 22, HeightRequest = 22, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
        var moonDisk = new BoxView { WidthRequest = 18, HeightRequest = 18, CornerRadius = 9, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
        var moonBite = new BoxView { WidthRequest = 15, HeightRequest = 15, CornerRadius = 7.5, HorizontalOptions = LayoutOptions.End, VerticalOptions = LayoutOptions.Start, Margin = new Thickness(0, -1, -2, 0) };
        moonHost.Children.Add(moonDisk);
        moonHost.Children.Add(moonBite);

        // Sun (core + 8 rays), built from primitives.
        var sunHost = new Grid { WidthRequest = 22, HeightRequest = 22, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
        var sunCore = new BoxView { WidthRequest = 11, HeightRequest = 11, CornerRadius = 5.5, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
        sunHost.Children.Add(sunCore);
        var rays = new List<BoxView>(8);
        for (int i = 0; i < 8; i++)
        {
            double angle = i * 45;
            var ray = new BoxView
            {
                WidthRequest = 2.4,
                HeightRequest = 6.0,
                CornerRadius = 1.2,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Start,
                Margin = new Thickness(0, 0.3, 0, 0)
            };
            rays.Add(ray);
            var arm = new Grid
            {
                WidthRequest = 22,
                HeightRequest = 22,
                Rotation = angle,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center,
                InputTransparent = false,
                Children = { ray }
            };
            sunHost.Children.Add(arm);
        }

        var moon = BuildIconButton("رفتن به تم تاریک", () => KandooTheme.Set(AppTheme.Dark), moonHost);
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
        bar.Children.Add(back);
        bar.Children.Add(moon);
        bar.Children.Add(sun);
        Grid.SetColumn(moon, 2);
        Grid.SetColumn(sun, 2);

        var divider = new BoxView { HeightRequest = 1, VerticalOptions = LayoutOptions.End };

        var container = new Grid();
        container.Children.Add(bar);
        container.Children.Add(divider);

        parts = new BarParts
        {
            BackButton = back,
            MoonButton = moon,
            SunButton = sun,
            MoonDisk = moonDisk,
            MoonBite = moonBite,
            SunCore = sunCore,
            SunRays = rays.ToArray(),
            Divider = divider,
            BarGrid = bar
        };
        return container;
    }

    private static Border BuildIconButton(string description, Action onClick, View icon)
    {
        var border = new Border
        {
            BackgroundColor = Colors.Transparent,
            StrokeThickness = 0,
            Padding = new Thickness(4),
            WidthRequest = 38,
            HeightRequest = 38,
            HorizontalOptions = LayoutOptions.End,
            VerticalOptions = LayoutOptions.Center,
            Content = icon
        };
        SemanticProperties.SetDescription(border, description);
        var recognizer = new TapGestureRecognizer();
        recognizer.Tapped += (_, _) =>
        {
            onClick();
            RefreshAll();
        };
        border.GestureRecognizers.Add(recognizer);
        return border;
    }
}
