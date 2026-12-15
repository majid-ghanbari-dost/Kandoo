namespace Kandoo.App;

/// <summary>
/// PO 2026-12-01 Stage-2 C-DESIGN §4/§6 — the one shared top bar every page carries:
///   [RTL row: «بازگشت» (only while the page is pushed, with real history back)
///    … spacer … Moon/Sun theme toggle at the far end — same position, same behavior everywhere]
/// M-031 §1/§2 (2026-11-27) — the back control is a tab-shaped «← بازگشت» at the left edge of the
/// title row, and the destination is decided by the page's PARENT, not by a blind history pop:
///   · a sub-page (product editor, invoice detail) returns to the page it was opened from,
///   · a top-level section page returns Home (PopToRoot keeps the workspace root instance),
///   · Home itself shows no back control at all,
///   · a page may install a leave guard (unsaved changes) that can veto the navigation.
/// Shared page chrome. The back action is intentionally a high-contrast rounded control,
/// while theme glyphs use native text rendering rather than overlapping raster-like boxes.
/// The bar re-tints immediately when the user changes theme.
/// PO-03 (PO test 2026-12-11): the back control and the light/dark toggle sit TOGETHER at the
/// LEFT end of a dedicated top bar on EVERY page (same place, same height), never inside the
/// page title row (where they ended up beside the title, in the middle of the wizard card, or at
/// the top right of Home).
/// </summary>
internal static class KandooTopBar
{
    /// <summary>
    /// PO-03: the controls live in the dedicated top bar on every page. The title-row
    /// integration below is kept only so that a future design can opt in again.
    /// </summary>
    private const bool PlaceControlsInTitleRow = false;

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
    private static readonly Color PageLight = Color.FromArgb("#FFF8E7");
    private static readonly Color PageDark = Color.FromArgb("#2A221C");
    private static readonly Color DividerLight = Color.FromArgb("#F0E4C2");
    private static readonly Color DividerDark = Color.FromArgb("#3D3225");

    // D-4 (PM ruling 2026-12-08, answers Q-M031-BACK-TAB-DARK-FILL): the back tab follows the
    // theme instead of #128's fixed cream. Light = design-system Wax (#F5E9C8); dark = #3A3027
    // (D-4's deep-wax fill, deliberately its own value and not the DarkWax token #3D3225).
    // Measured contrast of the label on the fill: Ink #2B1D0E on #F5E9C8 = 13.52:1,
    // DarkText #F4EBDD on #3A3027 = 10.89:1 — both far above the 4.5:1 floor.
    private static readonly Color BackTabLightFill = Color.FromArgb("#F5E9C8");
    private static readonly Color BackTabDarkFill = Color.FromArgb("#3A3027");
    private static readonly Color BackTabLightStroke = Color.FromArgb("#C9B88E");
    private static readonly Color BackTabDarkStroke = Color.FromArgb("#6C5A45");

    /// <param name="confirmLeave">
    /// Optional leave guard (the M-031 §2 unsaved-changes rule, also reachable through
    /// <see cref="SetLeaveGuard"/>): the back control asks it first and pops only on
    /// <c>true</c>. Default <c>null</c> keeps the plain behaviour for pages that do not opt in.
    /// </param>
    public static void Attach(
        ContentPage page,
        bool isSectionPage = false,
        bool isHomePage = false,
        Func<Task<bool>>? confirmLeave = null)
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

        if (confirmLeave is not null)
        {
            page.SetValue(LeaveGuardProperty, confirmLeave);
        }

        NavigationPage.SetHasNavigationBar(page, false);
        View original = (View)page.Content;
        page.Content = null; // detach before re-parenting
        page.SetValue(AttachedProperty, true);

        var bar = BuildTopBar(page, original, isSectionPage, isHomePage, out BarParts parts, out bool integrated);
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
        // Absorbed from PM PR #159 head `ccd3bc0` (M-042 / T-006, 2026-12-14): WINDOWS only.
        // WinUI can re-present a popped-back MAUI page with a fresh native visual subtree while
        // MAUI still holds IsVisible=true. A normal Update() is then a true->true no-op and the
        // native Button remains Collapsed. Re-assert the computed value with a real false->true
        // transition after the page has been re-presented. This replaces the r-5 500 ms
        // DispatchDelayed re-Update, which CI proved inert (byte-identical census on three heads;
        // MAUI pushes to the platform only on an actual value change, so a true->true re-Update
        // can never re-assert the native control). No visual or design change; the ruled
        // visibility rule, the journey gate and the pinned M-031 back control are untouched.
        page.Appearing += (_, _) =>
        {
            Update(page);
#if WINDOWS
            Microsoft.Maui.Controls.Application.Current?.Dispatcher.DispatchDelayed(
                TimeSpan.FromMilliseconds(250),
                () =>
                {
                    if (page.GetValue(PartsProperty) is not BarParts currentParts)
                    {
                        return;
                    }

                    bool hasParent =
                        !currentParts.IsHomePage &&
                        ((page.Navigation?.NavigationStack?.Count ?? 0) > 1 ||
                         (page.Navigation?.ModalStack?.Count ?? 0) > 0);
                    currentParts.BackButton.IsVisible = false;
                    currentParts.BackButton.IsVisible = hasParent;
                });
#endif
        };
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

    /// <summary>
    /// M-031 §2 — parent-based back navigation shared by the control, Esc and Alt+Left.
    /// A page-level leave guard (unsaved changes) can veto the navigation.
    /// </summary>
    public static async Task NavigateBackAsync(ContentPage page)
    {
        ArgumentNullException.ThrowIfNull(page);
        try
        {
            if ((page.Navigation?.ModalStack?.Count ?? 0) > 0)
            {
                await page.Navigation!.PopModalAsync();
                return;
            }

            int stackCount = page.Navigation?.NavigationStack?.Count ?? 0;
            if (stackCount <= 1)
            {
                // The page IS the navigation root (Home, or a section opened as root): there is
                // no parent to return to, so the control is hidden and nothing is popped.
                return;
            }

            if (page.GetValue(LeaveGuardProperty) is Func<Task<bool>> guard)
            {
                bool canLeave = await guard();
                if (!canLeave)
                {
                    AppCrashReports.LogNote("TopBar", "back vetoed by leave guard");
                    return;
                }
            }

            await page.Navigation!.PopAsync();
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine($"KandooTopBar back failed: {exception.Message}");
            AppCrashReports.Log?.Error("KandooTopBar", "back navigation failed", exception);
        }
    }

#if WINDOWS
    private static void AttachWindowsBackKeys(ContentPage page, Action goBack)
    {
        // Alt+Left is tracked locally (Menu key down/up) so the handler needs no extra WinAppSDK
        // input API beyond the routed key events the page already uses.
        bool altDown = false;

        if (page.Handler is not null)
        {
            OnHandlerChanged(page, EventArgs.Empty);
        }
        else
        {
            page.HandlerChanged += OnHandlerChanged;
        }

        void OnHandlerChanged(object? sender, EventArgs e)
        {
            if (page.Handler?.PlatformView is not Microsoft.UI.Xaml.UIElement element)
            {
                return;
            }

            page.HandlerChanged -= OnHandlerChanged;
            element.AddHandler(
                Microsoft.UI.Xaml.UIElement.KeyDownEvent,
                new Microsoft.UI.Xaml.Input.KeyEventHandler((_, args) =>
                {
                    if (args.Key == Windows.System.VirtualKey.Menu)
                    {
                        altDown = true;
                        return;
                    }

                    if (args.Key == Windows.System.VirtualKey.Left && altDown)
                    {
                        args.Handled = true;
                        goBack();
                        return;
                    }

                    // Esc is the keyboard equivalent; GoBack is the mouse's own back button.
                    if (args.Key is Windows.System.VirtualKey.Escape or Windows.System.VirtualKey.GoBack)
                    {
                        args.Handled = true;
                        // M-031 §2: Esc closes an open dropdown/popover before it navigates.
                        if (page.GetValue(EscapeInterceptorProperty) is Func<bool> interceptor &&
                            interceptor())
                        {
                            return;
                        }

                        goBack();
                    }
                }),
                handledEventsToo: true);

            element.AddHandler(
                Microsoft.UI.Xaml.UIElement.KeyUpEvent,
                new Microsoft.UI.Xaml.Input.KeyEventHandler((_, args) =>
                {
                    if (args.Key == Windows.System.VirtualKey.Menu)
                    {
                        altDown = false;
                    }
                }),
                handledEventsToo: true);
        }
    }
#endif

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
        public required bool IsHomePage { get; init; }
    }

    private static readonly BindableProperty LeaveGuardProperty =
        BindableProperty.CreateAttached(
            "KandooLeaveGuard",
            typeof(Func<Task<bool>>),
            typeof(KandooTopBar),
            null);

    private static readonly BindableProperty EscapeInterceptorProperty =
        BindableProperty.CreateAttached(
            "KandooEscapeInterceptor",
            typeof(Func<bool>),
            typeof(KandooTopBar),
            null);

    /// <summary>
    /// M-031 §2 — «Esc inside a text field first closes any open dropdown»: a page may consume the
    /// Escape key (returning <c>true</c>) for its own transient surface, e.g. an inline popover.
    /// </summary>
    public static void SetEscapeInterceptor(ContentPage page, Func<bool>? interceptor)
    {
        ArgumentNullException.ThrowIfNull(page);
        page.SetValue(EscapeInterceptorProperty, interceptor);
    }

    /// <summary>
    /// M-031 §2 — a page registers a guard that runs before the back control navigates away.
    /// Returning <c>false</c> keeps the operator on the form (unsaved-changes prompt).
    /// </summary>
    public static void SetLeaveGuard(ContentPage page, Func<Task<bool>>? guard)
    {
        ArgumentNullException.ThrowIfNull(page);
        page.SetValue(LeaveGuardProperty, guard);
    }

    private static void Update(ContentPage page)
    {
        if (page.GetValue(PartsProperty) is not BarParts parts)
        {
            return;
        }

        bool dark = KandooTheme.Current() == AppTheme.Dark;
        Color accent = dark ? DarkText : Ink;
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

        // M-031 §2 — back exists exactly when there is a parent to return to: never on Home,
        // and on a section page only when Home is still underneath it on the stack (a section
        // page that IS the navigation root has no parent, so no control is offered).
        int stackCount = 0;
        try
        {
            stackCount = page.Navigation?.NavigationStack?.Count ?? 0;
        }
        catch
        {
            stackCount = 0;
        }

        parts.BackButton.IsVisible = !parts.IsHomePage && (pushed || stackCount > 1);
        parts.BackButton.TextColor = accent;
        // D-4 (PM ruling 2026-12-08, Q-M031-BACK-TAB-DARK-FILL): the tab is theme-aware, not
        // fixed cream — Wax in light, D-4's dark wax #3A3027 in dark. Contrast: ink on Wax
        // 13.52:1, DarkText on #3A3027 10.89:1 (both >= 4.5:1).
        parts.BackButton.BackgroundColor = dark ? BackTabDarkFill : BackTabLightFill;
        parts.BackButton.BorderColor = dark ? BackTabDarkStroke : BackTabLightStroke;
        parts.BackButton.BorderWidth = 1;
        parts.MoonButton.IsVisible = !dark;
        parts.SunButton.IsVisible = dark;
        parts.MoonButton.BackgroundColor = dark ? BackTabDarkFill : BackTabLightFill;
        parts.SunButton.BackgroundColor = dark ? BackTabDarkFill : BackTabLightFill;
        parts.MoonButton.Stroke = dark ? BackTabDarkStroke : BackTabLightStroke;
        parts.SunButton.Stroke = dark ? BackTabDarkStroke : BackTabLightStroke;

        parts.BarGrid.BackgroundColor = dark ? PageDark : PageLight;
        parts.Divider.Color = dark ? DividerDark : DividerLight;
    }

    private static View BuildTopBar(ContentPage page, View original, bool isSectionPage, bool isHomePage, out BarParts parts, out bool integrated)
    {
        // M-031 §1 — tab-shaped control with the left arrow on the LEFT side of the word. The
        // button itself is laid out L2R so the bidi algorithm cannot move the arrow to the right
        // end of the label; the Persian word keeps its own right-to-left glyph order.
        // Fill/border/label colours come from ApplyThemeColors (D-4: theme-aware, light Wax
        // #F5E9C8 / dark #3A3027), so the builder starts transparent.
        var back = new Button
        {
            Text = "← بازگشت",
            FlowDirection = FlowDirection.LeftToRight,
            FontFamily = "Vazirmatn",
            FontSize = 15,
            FontAttributes = FontAttributes.Bold,
            BackgroundColor = Colors.Transparent,
            Padding = new Thickness(18, 6),
            MinimumHeightRequest = 40,
            HeightRequest = 40,
            MinimumWidthRequest = 108,
            CornerRadius = 10,
            BorderWidth = 1,
            HorizontalOptions = LayoutOptions.Start,
            VerticalOptions = LayoutOptions.Center
        };
        back.Clicked += async (_, _) => await NavigateBackAsync(page);
        // main (#128) worded the accessible name as the parent return; M-031 §2 keeps it.
        SemanticProperties.SetDescription(back, "بازگشت به صفحهٔ قبلی");

#if WINDOWS
        // M-031 §2 — Esc and Alt+Left are the keyboard equivalents of the back control.
        AttachWindowsBackKeys(page, () => _ = NavigateBackAsync(page));
#endif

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

        // PO-03: a LEFT-to-right bar, so column 0 is the LEFT end of the window: the back
        // control first, the theme toggle right after it, the rest of the row empty. The same bar
        // sits on every page at the same height; it never moves into the page content.
        var bar = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Star)
            },
            Padding = new Thickness(10, 2),
            ColumnSpacing = 8,
            HeightRequest = 46,
            FlowDirection = FlowDirection.LeftToRight
        };

        integrated = PlaceControlsInTitleRow && TryPlaceControlsBesidePageTitle(original, back, moon, sun);
        if (!integrated)
        {
            bar.Children.Add(back);
            bar.Children.Add(moon);
            bar.Children.Add(sun);
            Grid.SetColumn(back, 0);
            Grid.SetColumn(moon, 1);
            Grid.SetColumn(sun, 1);
            back.HorizontalOptions = LayoutOptions.Start;
            moon.HorizontalOptions = LayoutOptions.Start;
            sun.HorizontalOptions = LayoutOptions.Start;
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
            IsSectionPage = isSectionPage,
            IsHomePage = isHomePage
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
                    // M-031 §1: the back control owns the LEFT corner of the content container and
                    // the theme toggle keeps the same row position on every page (§6 consistency).
                    Grid.SetColumn(title, 0);
                    Grid.SetColumn(back, 2);
                    Grid.SetColumn(moon, 1);
                    Grid.SetColumn(sun, 1);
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
