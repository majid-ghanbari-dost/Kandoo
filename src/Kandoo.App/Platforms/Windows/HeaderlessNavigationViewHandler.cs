#if WINDOWS
using Microsoft.Maui.Handlers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WinFrame = Microsoft.UI.Xaml.Controls.Frame;
using WinVisibility = Microsoft.UI.Xaml.Visibility;

namespace Kandoo.App.WinUI;

/// <summary>
/// PM 2026-12-05 finding — "extra NavigationPage bar". On Windows the NavigationPage is
/// hosted by a WinUI <see cref="NavigationView"/> (MAUI RootNavigationView) whose header row
/// paints a duplicate page title plus a back chevron. This handler suppresses that platform
/// header when the host frame loads and on every navigation.
///
/// The main suppression is at the MAUI source level (KandooNavigation): every page — root and
/// pushed — gets HasNavigationBar=false and HasBackButton=false, so MAUI's own bindings keep
/// the toolbar, header content and chevron collapsed. This handler is the platform-level
/// safety net for startup/toolbar-attach ordering residue.
///
/// NOTE (learned the hard way, fac99b8 evidence run): do NOT re-assert the suppression from
/// property-changed callbacks on the NavigationView. RootNavigationView.UpdateToolbarPlacement
/// re-assigns Header=Toolbar whenever it observes Header==null, which re-fires the callback —
/// a perpetual dispatcher feedback cycle that starves UI Automation (installed-app evidence
/// capture failed with FindAll timeouts 0x80131505). One-shot suppression on Loaded/Navigated
/// plus the source-level HasNavigationBar/HasBackButton fix converges and is UIA-safe.
///
/// Scope is purely visual: the NavigationPage still owns the navigation stack, so rail
/// navigation, page pushes/pops, the KandooTopBar Back chip and the OS title bar/caption
/// buttons are untouched. Registered only on the Windows target (#if WINDOWS).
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
        if (sender is WinFrame frame) SuppressNowAndAfterSettle(frame);
    }

    private void OnNavigated(object sender, Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        if (sender is WinFrame frame) SuppressNowAndAfterSettle(frame);
    }

    private void SuppressNowAndAfterSettle(WinFrame frame)
    {
        SuppressAround(frame); // immediate, for the steady state
        // Deferred at Low priority: MAUI applies the pushed page's toolbar/back-button state at
        // Normal priority during the same pump cycle (SendHandlerUpdateAsync → appearing →
        // mapper → bindings), so a Low-priority re-assert runs AFTER those updates and leaves
        // the platform header collapsed when navigation settles. Exactly one extra pass per
        // navigation and NO property-changed callbacks — callbacks looped forever against
        // RootNavigationView.UpdateToolbarPlacement (Header==null ⇒ Header=Toolbar) and starved
        // UI Automation in the fac99b8 evidence run.
        try
        {
            frame.DispatcherQueue.TryEnqueue(
                Microsoft.UI.Dispatching.DispatcherQueuePriority.Low,
                () => SuppressAround(frame));
        }
        catch
        {
            // Best-effort: the immediate pass already ran.
        }
    }

    private void SuppressAround(DependencyObject node)
    {
        var nav = FindNavigationView(node);
        if (nav is null) return;
        try
        {
            // ClearValue first: it also removes the bindings RootNavigationView installed via
            // BindingOperations.SetBinding, so the platform stops re-showing the back button.
            nav.ClearValue(NavigationView.HeaderProperty);
            nav.Header = null;
            nav.AlwaysShowHeader = false;
            nav.ClearValue(NavigationView.IsBackButtonVisibleProperty);
            nav.IsBackButtonVisible = NavigationViewBackButtonVisible.Collapsed;
            nav.ClearValue(NavigationView.IsBackEnabledProperty);
            nav.IsBackEnabled = false;
            nav.IsPaneToggleButtonVisible = false;
            nav.IsSettingsVisible = false;
            // Do not reserve title-bar padding in the content region for a header we removed.
            nav.IsTitleBarAutoPaddingEnabled = false;
            // Collapse the header content host so the (now empty) toolbar row takes no space.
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

    private static NavigationView? FindNavigationView(DependencyObject node)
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
