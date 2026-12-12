namespace Kandoo.App;

internal enum AndroidStoreTab
{
    Review,
    Invoice,
    Products,
    More
}

/// <summary>Phone-sized Persian RTL shell and bottom navigation for Android store screens.</summary>
internal static class AndroidStorePhoneChrome
{
    /// <summary>
    /// M-028 §1: the owner's golden-hexagon brand logo (assets/brand, do-not-modify,
    /// D-N) in the phone app header. Same stable MauiImage id the desktop pages use
    /// ("kandoo_logo.png"), aspect ratio preserved in a shared visual box.
    /// </summary>
    public static Image CreateBrandLogo(double height = 40) => new()
    {
        Source = ImageSource.FromFile("kandoo_logo.png"),
        HeightRequest = height,
        Aspect = Aspect.AspectFit,
        VerticalOptions = LayoutOptions.Center,
        HorizontalOptions = LayoutOptions.Start
    };

    public static void AttachBottomNavigation(
        ContentPage host,
        Func<HubConnectionSettings?> settingsAccessor,
        AndroidStoreTab activeTab,
        bool isHome = false,
        bool isTopLevel = true)
    {
        var pageIsTopLevel = !isHome && isTopLevel;
        if (host.Content is Grid root)
        {
            if (root.RowDefinitions.Count == 0)
                root.RowDefinitions.Add(new RowDefinition(GridLength.Star));
            root.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var navigation = CreateBottomNavigation(host, settingsAccessor, activeTab, isTopLevel: pageIsTopLevel);
            Grid.SetColumnSpan(navigation, Math.Max(1, root.ColumnDefinitions.Count));
            root.Add(navigation, 0, root.RowDefinitions.Count - 1);
            return;
        }

        var content = host.Content;
        if (content is null)
            return;

        host.Content = null;
        var wrapper = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition(GridLength.Star),
                new RowDefinition(GridLength.Auto)
            }
        };
        wrapper.Add(content, 0, 0);
        wrapper.Add(CreateBottomNavigation(host, settingsAccessor, activeTab, isTopLevel: pageIsTopLevel), 0, 1);
        host.Content = wrapper;
    }

    public static View CreateBottomNavigation(
        ContentPage host,
        Func<HubConnectionSettings?> settingsAccessor,
        AndroidStoreTab activeTab,
        bool isTopLevel = false)
    {
        var bar = new Grid
        {
            BackgroundColor = StoreSidebarHelper.Ink,
            Padding = new Thickness(4, 5),
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star)
            },
            ColumnSpacing = 2
        };

        var tabs = new (AndroidStoreTab Tab, string Text)[]
        {
            (AndroidStoreTab.Review, "بازبینی"),
            (AndroidStoreTab.Invoice, "فاکتور"),
            (AndroidStoreTab.Products, "کالاها"),
            (AndroidStoreTab.More, "بیشتر")
        };

        for (var index = 0; index < tabs.Length; index++)
        {
            var (tab, text) = tabs[index];
            var button = new Button
            {
                Text = text,
                FontFamily = tab == activeTab ? "Vazirmatn-Bold" : "Vazirmatn",
                FontSize = 12,
                MinimumHeightRequest = 48,
                Padding = new Thickness(2, 5),
                CornerRadius = 8,
                BackgroundColor = tab == activeTab ? StoreSidebarHelper.Honey : Colors.Transparent,
                TextColor = tab == activeTab ? StoreSidebarHelper.Ink : StoreSidebarHelper.Cream
            };
            SemanticProperties.SetDescription(button, $"رفتن به بخش {text}");
            button.Clicked += async (_, _) =>
            {
                if (isTopLevel && tab == activeTab)
                    return;

                if (host is IStoreLeaveGuard leaveGuard && !await leaveGuard.ConfirmLeaveAsync())
                    return;

                // Sidebar tabs are siblings of Home, never children of the previously selected tab.
                // Keeping Home as the root makes system and in-page back parent-based and preserves
                // the parent page instance when a nested form is popped.
                await host.Navigation.PopToRootAsync();
                var rawSettings = settingsAccessor();
                var settings = HubConnectionResolver.Resolve(rawSettings) ?? rawSettings;
                Page destination = tab switch
                {
                    AndroidStoreTab.Review => CreateReviewPage(settings),
                    AndroidStoreTab.Invoice => new CreateInvoicePage(settings),
                    AndroidStoreTab.Products => new AndroidStoreProductsPage(settings),
                    _ => new AndroidStoreMorePage(settings)
                };
                if (destination is CreateInvoicePage or ReviewQueuePage)
                    AttachBottomNavigation((ContentPage)destination, () => settings, tab, isTopLevel: true);
                AndroidStoreOfflineBanner.Attach(destination as ContentPage ?? host);
                await host.Navigation.PushAsync(destination);
            };
            bar.Add(button, index, 0);
        }

        return bar;
    }

    public static Grid CreatePhoneRoot(
        ContentPage host,
        string title,
        View body,
        Func<HubConnectionSettings?> settingsAccessor,
        AndroidStoreTab activeTab,
        bool isTopLevel = false,
        Func<Task<bool>>? confirmLeave = null)
    {
        host.Title = title;
        host.FlowDirection = FlowDirection.RightToLeft;
        host.BackgroundColor = StoreSidebarHelper.PageSurface;

        var header = new Grid
        {
            BackgroundColor = StoreSidebarHelper.Ink,
            Padding = new Thickness(16, 10),
            FlowDirection = FlowDirection.LeftToRight,
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto)
            },
            ColumnSpacing = 10
        };
        var backButton = new Button
        {
            Text = "بازگشت ←",
            FlowDirection = FlowDirection.RightToLeft,
            FontSize = 14,
            FontFamily = "Vazirmatn-Bold",
            MinimumWidthRequest = 104,
            HeightRequest = 40,
            Padding = new Thickness(12, 0),
            CornerRadius = 10,
            BackgroundColor = StoreSidebarHelper.Cream,
            TextColor = StoreSidebarHelper.CreamSurfaceText,
            HorizontalOptions = LayoutOptions.Start,
            IsVisible = false
        };
        // Home is the root and intentionally has no in-page Back control. Once this page
        // is pushed, the same PopAsync target is used by the Android system-back gesture.
        host.Appearing += (_, _) =>
            backButton.IsVisible = (host.Navigation?.NavigationStack?.Count ?? 0) > 1;
        backButton.Clicked += async (_, _) =>
            await AndroidStoreBackNavigation.NavigateBackAsync(host, confirmLeave);
        SemanticProperties.SetDescription(backButton, "بازگشت به صفحهٔ والد");
        var titleLabel = new Label
        {
            Text = title,
            FontFamily = "Vazirmatn-Bold",
            FontSize = 20,
            TextColor = StoreSidebarHelper.Cream,
            FlowDirection = FlowDirection.RightToLeft,
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalTextAlignment = TextAlignment.Center
        };
        // M-028 §1 (PO ruling): the golden-hexagon mark rides in the phone app header too —
        // the Phone-Review-v2 board measures it at 34 x 34. RTL flow renders the second child
        // to the LEFT of the title, mirroring the sidebar's [logo][کندو] order. The theme toggle
        // keeps its PO-ordered fixed spot at the far end (column 2).
        var titleRow = new HorizontalStackLayout
        {
            Spacing = 10,
            VerticalOptions = LayoutOptions.Center
        };
        titleRow.Add(titleLabel);
        // The mark comes from the one shared factory (merged via #130); 34 px is the
        // Phone-Review-v2 board measure.
        var brandMark = CreateBrandLogo(34);
        brandMark.WidthRequest = 34;
        SemanticProperties.SetDescription(brandMark, "لوگوی کندو");
        titleRow.Add(brandMark);
        header.Add(backButton, 0, 0);
        header.Add(titleRow, 1, 0);
        // PO 2026-12-01 Stage-2 §4: fixed-position theme toggle at the far end of every page.
        header.Add(BuildHeaderThemeToggle(), 2, 0);

        var root = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Star),
                new RowDefinition(GridLength.Auto)
            }
        };
        root.Add(header, 0, 0);
        root.Add(body, 0, 1);
        root.Add(CreateBottomNavigation(host, settingsAccessor, activeTab, isTopLevel: isTopLevel), 0, 2);
        return root;
    }

    /// <summary>Moon/Sun toggle bound to the persisted app theme (Stage-2 PO 2026-12-01 §4).</summary>
    private static Button BuildHeaderThemeToggle()
    {
        var toggle = new Button
        {
            Text = KandooTheme.Current() == AppTheme.Dark ? "☀️" : "🌙",
            FontSize = 20,
            WidthRequest = 44,
            HeightRequest = 44,
            Padding = 0,
            BackgroundColor = Colors.Transparent,
            TextColor = StoreSidebarHelper.Cream
        };
        SemanticProperties.SetDescription(toggle, "تغییر تم روشن/تاریک");
        toggle.Clicked += (_, _) =>
        {
            var next = KandooTheme.Toggle();
            toggle.Text = next == AppTheme.Dark ? "☀️" : "🌙";
            KandooTopBar.RefreshAll();
        };
        return toggle;
    }

    private static ReviewQueuePage CreateReviewPage(HubConnectionSettings? settings) =>
        new(new ReviewQueueCoordinator(
            new FakeReviewQueueDataSource(),
            s => new HubReviewQueueDataSource(new HttpClient(), s)), settings);
}
