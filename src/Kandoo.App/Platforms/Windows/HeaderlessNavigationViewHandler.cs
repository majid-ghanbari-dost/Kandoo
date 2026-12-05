#if WINDOWS
using Microsoft.Maui.Handlers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinFrame = Microsoft.UI.Xaml.Controls.Frame;

namespace Kandoo.App.WinUI;

/// <summary>
/// PM 2026-12-05 finding — "extra NavigationPage bar". On Windows the NavigationPage is
/// hosted by a WinUI <see cref="NavigationView"/> whose MAUI RootNavigationView re-binds its
/// header to the platform toolbar on EVERY navigation, so a one-time suppression is undone
/// (which is why the bar reappeared on the Main workspace after the Setup page lost it). This
/// handler suppresses the platform header and re-asserts the suppression on the host frame's
/// persistent Navigated event, so the redundant bar stays removed across the Setup→Main swap
/// and every subsequent page change. The NavigationPage still owns the navigation stack, so
/// rail navigation, page pushes, the KandooTopBar Back chip and the OS title bar are
/// untouched. Registered only on the Windows target (#if WINDOWS).
/// </summary>
internal sealed class HeaderlessNavigationViewHandler : NavigationViewHandler
{
    protected override void ConnectHandler(WinFrame platformView)
    {
        base.ConnectHandler(platformView);
        platformView.Loaded += OnHostEvent;
        platformView.Navigated += OnHostNavigated; // persistent across every navigation
    }

    protected override void DisconnectHandler(WinFrame platformView)
    {
        platformView.Loaded -= OnHostEvent;
        platformView.Navigated -= OnHostNavigated;
        base.DisconnectHandler(platformView);
    }

    private void OnHostEvent(object sender, RoutedEventArgs e)
    {
        if (sender is WinFrame frame) SuppressAround(frame);
    }

    private void OnHostNavigated(WinFrame sender, Microsoft.UI.Xaml.Navigation.NavigationEventArgs args)
    {
        SuppressAround(sender);
    }

    private void SuppressAround(DependencyObject node)
    {
        var nav = FindNav(node);
        if (nav is null) return;
        try
        {
            // Clear MAUI's toolbar-driven bindings before assigning, so the platform cannot
            // re-show the back button on the next toolbar change.
            nav.ClearValue(NavigationView.IsBackButtonVisibleProperty);
            nav.ClearValue(NavigationView.IsBackEnabledProperty);
            nav.IsBackButtonVisible = NavigationViewBackButtonVisible.Collapsed;
            nav.IsBackEnabled = false;
            nav.AlwaysShowHeader = false;
            nav.Header = null;
            nav.PaneDisplayMode = NavigationViewPaneDisplayMode.LeftMinimal;
            nav.IsPaneOpen = false;
            nav.IsPaneToggleButtonVisible = false;
            // Do not reserve top padding for the title-bar area in the content region.
            nav.IsTitleBarAutoPaddingEnabled = false;
            // Collapse the header content host so the toolbar row takes no space.
            if (nav.GetTemplateChild("HeaderContent") is UIElement headerContent)
            {
                headerContent.Visibility = Visibility.Collapsed;
            }
        }
        catch
        {
            // A suppression failure must never break navigation: the KandooTopBar still renders.
        }
    }

    private static NavigationView? FindNav(DependencyObject node)
    {
        try
        {
            var current = node;
            while (current is not null)
            {
                if (current is NavigationView nav) return nav;
                current = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(current);
            }
        }
        catch { }
        return null;
    }
}
#endif
