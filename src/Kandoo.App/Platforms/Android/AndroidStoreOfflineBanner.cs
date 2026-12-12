using System.Runtime.CompilerServices;
using Kandoo.App.Logic;
using Microsoft.Maui.Networking;

namespace Kandoo.App;

/// <summary>Android store connection feedback with user-facing retry and Persian-only copy.</summary>
internal static class AndroidStoreOfflineBanner
{
    private static readonly ConditionalWeakTable<ContentPage, BannerState> States = new();

    public static void Attach(ContentPage page, Func<Task>? retry = null)
    {
        ArgumentNullException.ThrowIfNull(page);
        if (States.TryGetValue(page, out _))
            return;

        var bannerText = new Label
        {
            Text = HubServiceMessages.UnavailableMessage,
            TextColor = StoreSidebarHelper.Cream,
            FontFamily = "Vazirmatn-Bold",
            FontSize = 13,
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalTextAlignment = TextAlignment.Center
        };
        var retryButton = new Button
        {
            Text = HubServiceMessages.RetryLabel,
            TextColor = StoreSidebarHelper.CreamSurfaceText,
            BackgroundColor = StoreSidebarHelper.Cream,
            FontFamily = "Vazirmatn-Bold",
            FontSize = 13,
            MinimumHeightRequest = 44,
            Padding = new Thickness(14, 4),
            CornerRadius = 8,
            IsVisible = retry is not null
        };
        var state = new BannerState(bannerText, retryButton, retry);
        retryButton.Clicked += async (_, _) =>
        {
            var retryAction = state.Retry;
            if (retryAction is null)
                return;
            retryButton.IsEnabled = false;
            try
            {
                await retryAction();
            }
            catch (Exception exception)
            {
                AppCrashReports.Log?.Error("AndroidStoreOfflineBanner", "retry failed", exception);
                bannerText.Text = HubServiceMessages.ForFailure(exception, HubServiceMessages.UnexpectedMessage);
            }
            finally
            {
                retryButton.IsEnabled = true;
            }
        };

        var bannerContent = new VerticalStackLayout
        {
            Spacing = 6,
            Children = { bannerText, retryButton }
        };
        var banner = new Border
        {
            BackgroundColor = StoreSidebarHelper.Review,
            StrokeThickness = 0,
            Padding = new Thickness(12, 8),
            Content = bannerContent,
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
        var content = page.Content;
        if (content is null)
            return;
        page.Content = null;
        Grid.SetRow(content, 1);
        wrapper.Add(banner);
        wrapper.Add(content);
        page.Content = wrapper;

        state.Banner = banner;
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
            onAppearing(page, EventArgs.Empty);
    }

    public static void SetHubUnavailable(ContentPage page, bool unavailable, Func<Task>? retry = null)
    {
        if (!States.TryGetValue(page, out var state))
            return;

        state.HubUnavailable = unavailable;
        if (retry is not null)
        {
            state.Retry = retry;
            state.RetryButton.IsVisible = true;
        }
        MainThread.BeginInvokeOnMainThread(() =>
            state.Banner.IsVisible = IsOffline() || state.HubUnavailable);
    }

    public static bool IsOffline()
    {
        var access = Connectivity.Current.NetworkAccess;
        // NetworkAccess.Local is deliberately online: a phone may have LAN access to the service.
        return access is NetworkAccess.None or NetworkAccess.Unknown;
    }

    private sealed class BannerState(Label text, Button retryButton, Func<Task>? retry)
    {
        public Label Text { get; } = text;
        public Border Banner { get; set; } = null!;
        public Button RetryButton { get; } = retryButton;
        public Func<Task>? Retry { get; set; } = retry;
        public bool IsSubscribed { get; set; }
        public bool HubUnavailable { get; set; }
    }
}
