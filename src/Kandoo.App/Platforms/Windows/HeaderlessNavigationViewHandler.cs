#if WINDOWS
using Microsoft.Maui.Handlers;
using Microsoft.UI.Xaml.Controls;

namespace Kandoo.App.WinUI;

/// <summary>
/// PM 2026-12-05 finding — "extra NavigationPage bar". On Windows the NavigationPage is
/// hosted by a WinUI <see cref="NavigationView"/> that renders a top header pane (back
/// chevron + the page Title) above the app's shared KandooTopBar — a redundant second bar.
/// This handler suppresses that platform header pane: the back button is hidden, the header
/// cleared, and the pane collapsed/minimized so no leftover strip remains. Only the platform
/// chrome is affected: the NavigationPage still owns the navigation stack, so rail
/// navigation, page pushes, the KandooTopBar Back chip and the OS title bar are untouched.
/// Registered only on the Windows target (#if WINDOWS).
/// </summary>
internal sealed class HeaderlessNavigationViewHandler : NavigationViewHandler
{
    protected override NavigationView CreatePlatformView()
    {
        var view = base.CreatePlatformView();
        Suppress(view);
        // MAUI re-applies the header when the view is loaded and on navigation; re-assert the
        // suppression on Loaded so the platform header never reappears after the first map.
        view.Loaded += (_, _) => Suppress(view);
        return view;
    }

    private static void Suppress(NavigationView view)
    {
        if (view is null) return;
        try
        {
            view.IsBackButtonVisible = NavigationViewBackButtonVisible.Collapsed;
            view.IsBackEnabled = false;
            view.AlwaysShowHeader = false;
            view.Header = null;
            view.PaneDisplayMode = NavigationViewPaneDisplayMode.LeftMinimal;
            view.IsPaneOpen = false;
            view.IsPaneToggleButtonVisible = false;
            // Do not reserve top padding for the title-bar area in the content region.
            view.IsTitleBarAutoPaddingEnabled = false;
        }
        catch
        {
            // A suppression failure must never break navigation: the KandooTopBar still renders.
        }
    }
}
#endif
