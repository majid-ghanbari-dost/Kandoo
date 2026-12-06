using Kandoo.App.Logic;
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
    public static readonly Color DarkText = Color.FromArgb("#F4EBDD");
    public static readonly Color DarkInput = Color.FromArgb("#322820");
    public static readonly Color DarkMuted = Color.FromArgb("#B9AC93");
    public static readonly Color DarkBorder = Color.FromArgb("#8C7A68");

    public static Func<HubConnectionSettings?, Page>? AccountingPageFactory { get; set; }

    public static readonly TimeSpan DefaultLanHttpTimeout = TimeSpan.FromSeconds(8);

    /// <summary>
    /// The one Hub client the store pages share. DEF-10 (M-025 item 1): it now carries the session
    /// renewal handler, so a request made after the one-hour session expiry is renewed and retried
    /// instead of answering 401 and rendering an empty list. A page keeps using THIS method; no page
    /// knows about renewal.
    /// </summary>
    public static HttpClient CreateHubHttpClient() => new(new HubSessionRenewalHandler())
    {
        Timeout = DefaultLanHttpTimeout
    };

    /// <summary>True when the app is rendering dark (PO Moon switch, or KANDOO_THEME=dark in CI).</summary>
    public static bool IsDarkTheme() => KandooTheme.Current() == AppTheme.Dark;

    /// <summary>A field fill that follows the theme: dark input on a dark page, white on a light one.</summary>
    public static Color FieldBackground() => IsDarkTheme() ? DarkInput : CardWhite;

    /// <summary>The text colour that belongs on <see cref="FieldBackground"/>.</summary>
    public static Color FieldText() => IsDarkTheme() ? DarkText : Ink;

    /// <summary>The placeholder colour that belongs on <see cref="FieldBackground"/>.</summary>
    public static Color FieldPlaceholder() => IsDarkTheme() ? DarkMuted : MutedInk;

    /// <summary>The stroke colour that belongs on <see cref="FieldBackground"/>.</summary>
    public static Color FieldStroke() => IsDarkTheme() ? DarkBorder : BorderTan;

    public static void ApplyRoundedCorners(Border border, double cornerRadius = 16)
    {
        ArgumentNullException.ThrowIfNull(border);
        border.StrokeShape = new RoundRectangle
        {
            CornerRadius = new CornerRadius(cornerRadius)
        };
    }

    public static View AttachSidebar(
        ContentPage hostPage,
        VerticalStackLayout sidebarContainer,
        StoreSidebarSection activeSection,
        Func<HubConnectionSettings?> settingsAccessor)
    {
        ArgumentNullException.ThrowIfNull(hostPage);
        ArgumentNullException.ThrowIfNull(sidebarContainer);
        ArgumentNullException.ThrowIfNull(settingsAccessor);

        KandooTopBar.Attach(hostPage, isSectionPage: true);

        sidebarContainer.Children.Clear();
        sidebarContainer.BackgroundColor = Ink;
        sidebarContainer.WidthRequest = 220;
        sidebarContainer.Padding = new Thickness(16, 24);
        sidebarContainer.Spacing = 8;

        sidebarContainer.Add(new Label
        {
            Text = "کندو",
            FontFamily = "Vazirmatn-Bold",
            FontSize = 24,
            TextColor = Cream,
            Margin = new Thickness(4, 0, 4, 16)
        });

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
        sidebarContainer.IsVisible = false;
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

        await current.Navigation.PushAsync(destination);
        AppCrashReports.LogNote("Sidebar", $"pushed {destination.GetType().Name}");
    }

    // M-027 §1: the screen-audit harness must open the SAME review page the rail opens, so the
    // factory is shared rather than copied (a copy would drift and photograph a page no owner sees).
    internal static ReviewQueuePage CreateReviewPage(HubConnectionSettings? settings)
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
