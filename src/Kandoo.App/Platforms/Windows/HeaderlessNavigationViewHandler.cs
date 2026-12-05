#if WINDOWS
using Microsoft.Maui.Handlers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using WinFrame = Microsoft.UI.Xaml.Controls.Frame;
using WinVisibility = Microsoft.UI.Xaml.Visibility;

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
        platformView.Loaded += OnLoaded;
        platformView.Navigated += OnNavigated; // persistent across every navigation
    }

    protected override void DisconnectHandler(WinFrame platformView)
    {
        platformView.Loaded -= OnLoaded;
        platformView.Navigated -= OnNavigated;
        base.DisconnectHandler(platformView);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is WinFrame frame) SuppressAround(frame);
    }

    private void OnNavigated(object sender, Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        if (sender is WinFrame frame) SuppressAround(frame);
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
            var headerContent = FindDescendantByName(nav, "HeaderContent");
            if (headerContent is not null)
            {
                headerContent.Visibility = WinVisibility.Collapsed;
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
                current = VisualTreeHelper.GetParent(current);
            }
        }
        catch { }
        return null;
    }

    private static UIElement? FindDescendantByName(DependencyObject root, string name)
    {
        try
        {
            int count = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < count; i++)
            {
                var child = VisualTreeHelper.GetChild(root, i);
                if (child is FrameworkElement fe && fe.Name == name) return fe;
                var found = FindDescendantByName(child, name);
                if (found is not null) return found;
            }
        }
        catch { }
        return null;
    }
}
#endif
