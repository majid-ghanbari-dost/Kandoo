using Microsoft.Maui.Controls.Shapes;

namespace Kandoo.App;

public enum StoreSidebarSection
{
    None,
    Home,
    Review,
    Invoices,
    Products,
    Customers,
    Accounting,
    Devices,
    Settings
}

/// <summary>
/// Shared Windows v2 chrome helper for C-WIN-B store screens: builds the 220px right-hand
/// dark-ink navigation rail shown on the Windows boards (<c>*.dc.html</c>), hides it on
/// Android / narrow viewports, and applies 16px rounded corners in C# to avoid XamlC XFC0009.
/// </summary>
internal static class StoreSidebarHelper
{
    public static readonly Color Honey = Color.FromArgb("#F2A900");
    public static readonly Color Ink = Color.FromArgb("#2B1D0E");
    public static readonly Color Cream = Color.FromArgb("#FFF8E7");
    public static readonly Color Wax = Color.FromArgb("#F5E9C8");
    public static readonly Color Green = Color.FromArgb("#256B43");
    public static readonly Color Review = Color.FromArgb("#9A3B0A");
    public static readonly Color MutedInk = Color.FromArgb("#5A4630");
    public static readonly Color UnconfirmedBrown = Color.FromArgb("#6B5A3E");
    public static readonly Color BorderTan = Color.FromArgb("#C9B88E");
    public static readonly Color DividerCream = Color.FromArgb("#F0E4C2");
    public static readonly Color CardWhite = Color.FromArgb("#FFFFFF");

    // Dark-surface fallbacks — mirror the Dark* tokens in Resources/DesignTokens.xaml; used
    // when a page's resource dictionary is not reachable (M-026 §2 dark-theme contrast).
    private static readonly Color DarkCardFallback = Color.FromArgb("#2A221C");
    private static readonly Color DarkPageFallback = Color.FromArgb("#1F1710");
    private static readonly Color DarkInputFallback = Color.FromArgb("#322820");
    private static readonly Color DarkTextFallback = Color.FromArgb("#F4EBDD");
    private static readonly Color DarkMutedFallback = Color.FromArgb("#B9AC93");
    private static readonly Color DarkMutedDeepFallback = Color.FromArgb("#CDBC9F");
    private static readonly Color DarkReviewFallback = Color.FromArgb("#F19B6C");
    private static readonly Color DarkGreenFallback = Color.FromArgb("#6FD096");
    private static readonly Color DarkBorderFallback = Color.FromArgb("#8C7A68");
    private static readonly Color DarkWaxFallback = Color.FromArgb("#3D3225");

    /// <summary>True when the app is currently rendering the dark theme.</summary>
    public static bool IsDarkTheme =>
        KandooTheme.Current() == AppTheme.Dark;

    /// <summary>
    /// Resolves a design-token color from the application resource dictionary (so XAML token
    /// edits flow here), falling back to the mirrored constant when resources are not
    /// reachable (unit tests, very early startup). Never throws.
    /// </summary>
    private static Color ResolveToken(string key, Color fallback)
    {
        try
        {
            if (Application.Current?.Resources is { } resources
                && resources.TryGetValue(key, out var value)
                && value is Color color)
            {
                return color;
            }
        }
        catch
        {
            // Resource lookup must never break row construction.
        }
        return fallback;
    }

    /// <summary>Card background: White in light, DarkCard in dark.</summary>
    public static Color CardSurface =>
        IsDarkTheme ? ResolveToken("DarkCard", DarkCardFallback) : CardWhite;

    /// <summary>Page background: Cream in light, DarkPage in dark.</summary>
    public static Color PageSurface =>
        IsDarkTheme ? ResolveToken("DarkPage", DarkPageFallback) : Cream;

    /// <summary>Field input background: White in light, DarkInput in dark.</summary>
    public static Color FieldBackground =>
        IsDarkTheme ? ResolveToken("DarkInput", DarkInputFallback) : CardWhite;

    /// <summary>Primary text on fields/surfaces: Ink in light, DarkText in dark.</summary>
    public static Color FieldText =>
        IsDarkTheme ? ResolveToken("DarkText", DarkTextFallback) : Ink;

    /// <summary>Placeholder text: Muted in light, DarkMuted in dark (>= 4.5:1 on fields).</summary>
    public static Color FieldPlaceholder =>
        IsDarkTheme ? ResolveToken("DarkMuted", DarkMutedFallback) : UnconfirmedBrown;

    /// <summary>Secondary/helper text: MutedDeep in light, DarkMutedDeep in dark.</summary>
    public static Color SecondaryText =>
        IsDarkTheme ? ResolveToken("DarkMutedDeep", DarkMutedDeepFallback) : MutedInk;

    /// <summary>Field border: BorderTan in light, DarkBorder in dark.</summary>
    public static Color FieldBorder =>
        IsDarkTheme ? ResolveToken("DarkBorder", DarkBorderFallback) : BorderTan;

    /// <summary>Wax chip/row background: Wax in light, DarkWax in dark.</summary>
    public static Color WaxSurface =>
        IsDarkTheme ? ResolveToken("DarkWax", DarkWaxFallback) : Wax;

    /// <summary>Warning/error status text: Review in light, DarkReview in dark.</summary>
    public static Color StatusReview =>
        IsDarkTheme ? ResolveToken("DarkReview", DarkReviewFallback) : Review;

    /// <summary>Success/amount status text: Green in light, DarkGreen in dark.</summary>
    public static Color StatusGreen =>
        IsDarkTheme ? ResolveToken("DarkGreen", DarkGreenFallback) : Green;

    public static Func<HubConnectionSettings?, Page>? AccountingPageFactory { get; set; }

    public static readonly TimeSpan DefaultLanHttpTimeout = TimeSpan.FromSeconds(8);

    public static HttpClient CreateHubHttpClient() =>
        new(new Kandoo.App.Logic.OwnerSessionRenewalHandler())
        {
            Timeout = DefaultLanHttpTimeout
        };

    public static void ApplyRoundedCorners(Border border, double cornerRadius = 16)
    {
        ArgumentNullException.ThrowIfNull(border);
        border.StrokeShape = new RoundRectangle
        {
            CornerRadius = new CornerRadius(cornerRadius)
        };
    }

    /// <summary>M-030 §4 content column: 960 px for forms and the home page, 1180 px for
    /// lists and tables.</summary>
    public const double FormContentMaxWidth = 960;
    public const double ListContentMaxWidth = 1180;

    /// <summary>
    /// M-030 §4 (PO ruling, screenshot 32): page content sits in a CENTRED container — at most
    /// <paramref name="maxContentWidth"/> wide (960 px forms/home, 1180 px lists/tables), never
    /// hugging the rail, and always at least 40 px clear of the sidebar and the window edge (the
    /// horizontal padding floor). In a narrow window the container simply shrinks: the padding
    /// keeps the margins while MaximumWidthRequest stops the stretch. Applied centrally here so
    /// every rail page obeys the rule without per-page XAML edits; safe no-op when the page shape
    /// is not the standard [rail | ScrollView] grid.
    /// </summary>
    private static void ApplyContentContainer(VerticalStackLayout sidebarContainer, double maxContentWidth)
    {
        try
        {
            if (sidebarContainer.Parent is not Grid root)
            {
                return;
            }

            foreach (var child in root.Children)
            {
                if (ReferenceEquals(child, sidebarContainer) || child is not View contentHost)
                {
                    continue;
                }

                if (Grid.GetColumn(contentHost) == 0)
                {
                    continue; // the rail itself
                }

                var content = contentHost is ScrollView scroll ? scroll.Content : contentHost;
                if (content is null)
                {
                    continue;
                }

                content.MaximumWidthRequest = maxContentWidth;
                content.HorizontalOptions = LayoutOptions.Center;
                if (content is Layout pad && (pad.Padding.Left < 40 || pad.Padding.Right < 40))
                {
                    pad.Padding = new Thickness(
                        Math.Max(40, pad.Padding.Left), pad.Padding.Top,
                        Math.Max(40, pad.Padding.Right), pad.Padding.Bottom);
                }
            }
        }
        catch (Exception exception)
        {
            // Layout shaping must never break page construction.
            System.Diagnostics.Debug.WriteLine($"ApplyContentContainer skipped: {exception.Message}");
        }
    }

    /// <summary>
    /// PO Android test 2026-12-21 (PM, M-049 Task 2): on the phone the rail does not exist. The
    /// hidden rail still kept its 220 px column and the 40 px padding floor / centred maximum width
    /// of the desktop content column squeezed the page into a thin strip on first render. The phone
    /// gives the whole width to the content: rail column collapsed, content Fill, 16 px side padding.
    /// </summary>
    internal static void ApplyPhoneContentLayout(VerticalStackLayout sidebarContainer)
    {
        try
        {
            sidebarContainer.WidthRequest = 0;
            sidebarContainer.MinimumWidthRequest = 0;
            sidebarContainer.Padding = new Thickness(0);
            sidebarContainer.IsVisible = false;
            if (sidebarContainer.Parent is not Grid root)
            {
                return;
            }

            var railColumn = Grid.GetColumn(sidebarContainer);
            if (railColumn >= 0 && railColumn < root.ColumnDefinitions.Count)
            {
                root.ColumnDefinitions[railColumn].Width = new GridLength(0);
            }

            foreach (var child in root.Children)
            {
                if (ReferenceEquals(child, sidebarContainer) || child is not View contentHost ||
                    Grid.GetColumn(contentHost) == railColumn)
                {
                    continue;
                }

                var content = contentHost is ScrollView scroll ? scroll.Content : contentHost;
                if (content is null)
                {
                    continue;
                }

                content.MaximumWidthRequest = double.PositiveInfinity;
                content.HorizontalOptions = LayoutOptions.Fill;
                if (content is Layout pad)
                {
                    pad.Padding = new Thickness(16, pad.Padding.Top, 16, pad.Padding.Bottom);
                }
            }
        }
        catch (Exception exception)
        {
            System.Diagnostics.Debug.WriteLine($"ApplyPhoneContentLayout skipped: {exception.Message}");
        }
    }

    public static View AttachSidebar(
        ContentPage hostPage,
        VerticalStackLayout sidebarContainer,
        StoreSidebarSection activeSection,
        Func<HubConnectionSettings?> settingsAccessor,
        bool formLayout = false)
    {
        ArgumentNullException.ThrowIfNull(hostPage);
        ArgumentNullException.ThrowIfNull(sidebarContainer);
        ArgumentNullException.ThrowIfNull(settingsAccessor);

        // M-031 §2 — the rail's top-level pages are still children of Home: the back control
        // pops to the workspace root (never Home itself, which has no parent).
        KandooTopBar.Attach(
            hostPage,
            isSectionPage: true,
            isHomePage: activeSection == StoreSidebarSection.Home);

        // M-030 §4 (main, #128): the centred content container is applied centrally here, so the
        // pages carry no per-page width/centring XAML (this lane dropped its own copy).
#if !ANDROID
        ApplyContentContainer(sidebarContainer,
            activeSection == StoreSidebarSection.Home || formLayout ? FormContentMaxWidth : ListContentMaxWidth);
#endif

        sidebarContainer.Children.Clear();
        sidebarContainer.BackgroundColor = Ink;
        sidebarContainer.WidthRequest = 220;
        sidebarContainer.Padding = new Thickness(16, 24);
        sidebarContainer.Spacing = 8;

        // M-028 §1 (PO ruling): the golden-hexagon brand mark sits to the LEFT of «کندو» at the
        // top of the rail, and the rail is on every page, so the logo is on every page. The row
        // is pinned LeftToRight so RTL page flow can never flip the [logo][word] order.
        var brandRow = new HorizontalStackLayout
        {
            FlowDirection = FlowDirection.LeftToRight,
            Spacing = 10,
            Margin = new Thickness(4, 0, 4, 16)
        };
        var brandMark = new Image
        {
            Source = "kandoo_logo.png",
            HeightRequest = 32,
            WidthRequest = 32,
            Aspect = Aspect.AspectFit,
            VerticalOptions = LayoutOptions.Center
        };
        SemanticProperties.SetDescription(brandMark, "لوگوی کندو");
        brandRow.Add(brandMark);
        brandRow.Add(new Label
        {
            Text = "کندو",
            FontFamily = "Vazirmatn-Bold",
            FontSize = 24,
            TextColor = Cream,
            VerticalTextAlignment = TextAlignment.Center
        });
        sidebarContainer.Add(brandRow);

        // PO 2026-12-01 Stage-2 §6: nav carries «خانه» (back to the store workspace),
        // and Active vs Hover must be visually distinct.
        var items = new (StoreSidebarSection Section, string Label)[]
        {
            (StoreSidebarSection.Home, "خانه"),
            (StoreSidebarSection.Review, "صف بازبینی"),
            (StoreSidebarSection.Invoices, "فاکتورها"),
            (StoreSidebarSection.Products, "کالاها"),
            (StoreSidebarSection.Customers, "مشتری‌ها"),
            (StoreSidebarSection.Accounting, "حسابداری"),
            (StoreSidebarSection.Devices, "دستگاه‌ها و دسترسی"),
            (StoreSidebarSection.Settings, "تنظیمات"),
        };

        var hoverFill = Color.FromArgb("#3B2F22");
        foreach (var (section, label) in items)
        {
            var isHome = section == StoreSidebarSection.Home;
            // Home is a real section: on the workspace root it is the highlighted rail item
            // (the root hosts the review-queue summary), so the active state is not
            // reserved for non-Home sections anymore.
            var isActive = section == activeSection;

            // Accessibility fix (PO 2026-12-02 closure order §5): the rail item must be a REAL
            // Button. A Border+TapGestureRecognizer exposes no UIA automation peer, so screen
            // readers, keyboards and UI Automation could never invoke the rail; the resting
            // visual is unchanged (same colors, typography, padding, 8px corners).
            var item = new Button
            {
                Text = label,
                FontFamily = isActive ? "Vazirmatn-Bold" : "Vazirmatn",
                FontSize = 15,
                TextColor = isActive ? Ink : Cream,
                BackgroundColor = isActive ? Honey : Colors.Transparent,
                BorderWidth = 0,
                CornerRadius = 8,
                Padding = new Thickness(12, 10),
                MinimumWidthRequest = 0,
                MinimumHeightRequest = 44,
                HorizontalOptions = LayoutOptions.Fill,
                VerticalOptions = LayoutOptions.Center,
                LineBreakMode = LineBreakMode.NoWrap
            };
#if WINDOWS
            // WinUI buttons center their content and this MAUI version has no Button text
            // alignment API; the board rail is start-aligned (right in RTL), so align the
            // native content once the handler exists.
            item.HandlerChanged += (_, _) =>
            {
                if (item.Handler?.PlatformView is Microsoft.UI.Xaml.Controls.Button nativeButton)
                {
                    nativeButton.HorizontalContentAlignment = Microsoft.UI.Xaml.HorizontalAlignment.Right;
                }
            };
#endif
            SemanticProperties.SetDescription(item, isHome ? "رفتن به خانهٔ فروشگاه" : $"رفتن به {label}");

            void SetHover(bool hovering)
            {
                if (isActive)
                {
                    return;
                }

                item.BackgroundColor = hovering ? hoverFill : Colors.Transparent;
                item.TextColor = Cream;
            }

            var pointer = new PointerGestureRecognizer();
            pointer.PointerEntered += (_, _) => SetHover(true);
            pointer.PointerExited += (_, _) => SetHover(false);
            item.GestureRecognizers.Add(pointer);

            item.Clicked += async (_, _) =>
            {
                if (isHome)
                {
                    try
                    {
                        // Stage-2 evidence: the installed app must show WHY a Home tap did or
                        // did not reach the workspace root (a silent no-op here failed the
                        // evidence pass with zero diagnostics).
                        var stackCount = hostPage.Navigation?.NavigationStack?.Count ?? 0;
                        AppCrashReports.Log?.Write("INFO", "Sidebar", $"home clicked, stackCount={stackCount}");
                        if (stackCount > 1)
                        {
                            await hostPage.Navigation.PopToRootAsync();
                            AppCrashReports.Log?.Write("INFO", "Sidebar",
                                $"home PopToRoot done, stackCount={hostPage.Navigation?.NavigationStack?.Count ?? 0}");
                        }
                    }
                    catch (Exception exception)
                    {
                        System.Diagnostics.Debug.WriteLine($"sidebar home failed: {exception.Message}");
                        AppCrashReports.Log?.Error("Sidebar", "home PopToRoot failed", exception);
                    }

                    return;
                }

                if (section == activeSection)
                {
                    return;
                }

                await NavigateAsync(hostPage, section, settingsAccessor());
            };
            sidebarContainer.Add(item);
        }

#if ANDROID
        ApplyPhoneContentLayout(sidebarContainer);
#else
        sidebarContainer.IsVisible = hostPage.Width <= 0 || hostPage.Width >= 760;
        hostPage.SizeChanged += (_, _) =>
        {
            if (hostPage.Width > 0)
            {
                sidebarContainer.IsVisible = hostPage.Width >= 760;
            }
        };
#endif

        return sidebarContainer;
    }

    private static async Task NavigateAsync(
        ContentPage current,
        StoreSidebarSection target,
        HubConnectionSettings? rawSettings)
    {
        var settings = HubConnectionResolver.Resolve(rawSettings) ?? rawSettings;
        Page? destination = target switch
        {
            StoreSidebarSection.Home => null,
            StoreSidebarSection.Review => CreateReviewPage(settings),
            StoreSidebarSection.Invoices => new InvoicesListPage(settings),
            StoreSidebarSection.Products => new ProductsPage(settings),
            StoreSidebarSection.Customers => new CustomersPage(settings),
            StoreSidebarSection.Accounting => AccountingPageFactory?.Invoke(settings) ?? new AccountingPage(settings),
            StoreSidebarSection.Devices => new DevicesPage(settings),
            StoreSidebarSection.Settings => new SettingsPage(settings),
            _ => null
        };

        if (destination is null)
        {
            await KandooDialog.ShowAsync(current, "کندو", "این بخش هنوز در دسترس نیست.", "متوجه شدم");
            return;
        }

        // M-031 §2: the seven sidebar sections are SIBLINGS, not a stack — switching tabs must
        // always leave exactly «Home → section», so back from any section lands on Home whichever
        // page the operator was on before.
        //
        // PO-02 (PO test 2026-12-11): the old code did PopToRootAsync and then PushAsync on the
        // popped page's own Navigation. Once a page is popped its Navigation no longer reaches
        // the NavigationPage, so the push went nowhere and the operator was left on Home and had
        // to click the tab again. Now the destination is inserted UNDER the current page while
        // that page is still attached, the pages in between are removed, and the current page is
        // popped: one transition straight to the target, never through Home.
        var navigation = current.Navigation;
        if (navigation is null)
        {
            return;
        }

        var stack = navigation.NavigationStack;
        if (stack.Count > 1 && stack.Contains(current))
        {
            foreach (var stale in stack.Skip(1).Where(page => !ReferenceEquals(page, current)).ToList())
            {
                navigation.RemovePage(stale);
            }

            navigation.InsertPageBefore(destination, current);
            await navigation.PopAsync();
        }
        else
        {
            await navigation.PushAsync(destination);
        }

        AppCrashReports.LogNote("Sidebar", $"opened {destination.GetType().Name} stackCount={navigation.NavigationStack.Count}");
    }

    private static ReviewQueuePage CreateReviewPage(HubConnectionSettings? settings)
    {
        // PO 2026-12-03: «صف بازبینی» must open the SAME page from every rail entry. Respect
        // the persisted demo/real choice exactly like the workspace root (MainPage) does, so
        // the queue never silently switches data sources depending on the entry path.
        var coordinator = new ReviewQueueCoordinator(
            new FakeReviewQueueDataSource(),
            s => new HubReviewQueueDataSource(CreateHubHttpClient(), s));
        if (ReviewModeStore.ShouldRunReal())
        {
            coordinator.UseReal();
        }

        return new ReviewQueuePage(coordinator, settings);
    }
}
