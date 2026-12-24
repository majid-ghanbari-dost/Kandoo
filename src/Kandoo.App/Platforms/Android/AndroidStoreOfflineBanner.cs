using System.Runtime.CompilerServices;
using Microsoft.Maui.Networking;

namespace Kandoo.App;

/// <summary>
/// Android-only network state banner for the store workspace. A local-only
/// network is considered available because the store Hub is normally on LAN.
/// </summary>
internal static class AndroidStoreOfflineBanner
{
    private static readonly ConditionalWeakTable<ContentPage, BannerState> States = new();

    public static void Attach(ContentPage page)
    {
        ArgumentNullException.ThrowIfNull(page);
        if (States.TryGetValue(page, out _))
        {
            return;
        }

        var content = page.Content;
        if (content is null)
        {
            return;
        }

        // PO Android test 2026-12-21: store-facing text never says «Hub» (PO12 rule).
        var bannerText = new Label
        {
            Text = "ارتباط با کامپیوتر مرکزی فروشگاه برقرار نیست؛ داده‌ها ممکن است ذخیره‌شده یا قدیمی باشند.",
            TextColor = StoreSidebarHelper.Cream,
            FontFamily = "Vazirmatn-Bold",
            FontSize = 13,
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalTextAlignment = TextAlignment.Center
        };
        var banner = new Border
        {
            BackgroundColor = StoreSidebarHelper.Review,
            StrokeThickness = 0,
            Padding = new Thickness(12, 8),
            Content = bannerText,
            IsVisible = IsOffline()
        };
        StoreSidebarHelper.ApplyRoundedCorners(banner, 8);

        var wrapper = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Star)
            }
        };
        page.Content = null;
        Grid.SetRow(content, 1);
        wrapper.Add(banner);
        wrapper.Add(content);
        page.Content = wrapper;

        var state = new BannerState(banner);
        States.Add(page, state);

        EventHandler<ConnectivityChangedEventArgs> onConnectivityChanged = (_, _) =>
            MainThread.BeginInvokeOnMainThread(() => state.Banner.IsVisible = IsOffline() || state.HubUnavailable);
        EventHandler onAppearing = (_, _) =>
        {
            if (!state.IsSubscribed)
            {
                Connectivity.Current.ConnectivityChanged += onConnectivityChanged;
                state.IsSubscribed = true;
            }
            state.Banner.IsVisible = IsOffline() || state.HubUnavailable;
        };
        EventHandler onDisappearing = (_, _) =>
        {
            if (state.IsSubscribed)
            {
                Connectivity.Current.ConnectivityChanged -= onConnectivityChanged;
                state.IsSubscribed = false;
            }
        };

        page.Appearing += onAppearing;
        page.Disappearing += onDisappearing;
        if (page.IsVisible)
        {
            onAppearing(page, EventArgs.Empty);
        }
    }

    public static void SetHubUnavailable(ContentPage page, bool unavailable)
    {
        if (!States.TryGetValue(page, out var state))
        {
            return;
        }
        state.HubUnavailable = unavailable;
        MainThread.BeginInvokeOnMainThread(() =>
            state.Banner.IsVisible = IsOffline() || state.HubUnavailable);
    }

    public static bool IsOffline()
    {
        var access = Connectivity.Current.NetworkAccess;
        // NetworkAccess.Local is deliberately online: a phone may have LAN
        // access to the Hub even when the router has no Internet connection.
        return access is NetworkAccess.None or NetworkAccess.Unknown;
    }

    private sealed class BannerState(Border banner)
    {
        public Border Banner { get; } = banner;
        public bool IsSubscribed { get; set; }
        public bool HubUnavailable { get; set; }
    }
}
