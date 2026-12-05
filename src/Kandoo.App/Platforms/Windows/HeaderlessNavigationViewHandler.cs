#if WINDOWS
using Microsoft.Maui.Handlers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinFrame = Microsoft.UI.Xaml.Controls.Frame;

namespace Kandoo.App.WinUI;

/// <summary>
/// PM 2026-12-05 finding — "extra NavigationPage bar". On Windows the NavigationPage is
/// hosted by a WinUI <see cref="NavigationView"/> that renders a top header pane (back
/// chevron + the page Title) above the app's shared KandooTopBar — a redundant second bar.
/// This handler suppresses that platform header pane. The NavigationPage still owns the
/// navigation stack, so rail navigation, page pushes, the KandooTopBar Back chip and the OS
/// title bar are untouched. Registered only on the Windows target (#if WINDOWS).
/// </summary>
internal sealed class HeaderlessNavigationViewHandler : NavigationViewHandler
{
    // NavigationViewHandler hosts content in a Frame; the surrounding NavigationView is found
    // in the visual ancestors once the frame is loaded. We walk up and suppress its header.
    protected override void ConnectHandler(WinFrame platformView)
    {
        base.ConnectHandler(platformView);
        platformView.Loaded += OnFrameLoaded;
    }

    protected override void DisconnectHandler(WinFrame platformView)
    {
        platformView.Loaded -= OnFrameLoaded;
        base.DisconnectHandler(platformView);
    }

    private static void OnFrameLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is WinFrame frame)
        {
            SuppressHeader(frame);
        }
    }

    private static void SuppressHeader(DependencyObject node)
    {
        try
        {
            var current = node;
            while (current is not null)
            {
                if (current is NavigationView nav)
                {
                    nav.IsBackButtonVisible = NavigationViewBackButtonVisible.Collapsed;
                    nav.IsBackEnabled = false;
                    nav.AlwaysShowHeader = false;
                    nav.Header = null;
                    nav.PaneDisplayMode = NavigationViewPaneDisplayMode.LeftMinimal;
                    nav.IsPaneOpen = false;
                    nav.IsPaneToggleButtonVisible = false;
                    // Do not reserve top padding for the title-bar area in the content region.
                    nav.IsTitleBarAutoPaddingEnabled = false;
                    return;
                }
                current = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(current);
            }
        }
        catch
        {
            // A suppression failure must never break navigation: the KandooTopBar still renders.
        }
    }
}
#endif
