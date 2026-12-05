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
/// paints a duplicate page title plus a back chevron. RootNavigationView (re)assigns
/// <c>Header = Toolbar</c> and re-establishes IsBackButtonVisible/IsBackEnabled bindings EVERY
/// time the toolbar attaches or the header mutates — after the Setup→Main swap this happens
/// AFTER a one-shot suppression, which is why the bar came back on the Main window.
///
/// This handler therefore re-asserts the suppression whenever MAUI touches those properties:
/// it registers property-changed callbacks on the host NavigationView and posts the
/// suppression to the dispatcher (avoiding re-entrancy while MAUI is mid-update), in addition
/// to running it on the host frame's Loaded/Navigated events. Setting the same constant value
/// twice is a no-op, so the re-assert loop always settles.
///
/// Scope is purely visual: the NavigationPage still owns the navigation stack, so rail
/// navigation, page pushes/pops, the KandooTopBar Back chip and the OS title bar/caption
/// buttons are untouched. Registered only on the Windows target (#if WINDOWS).
/// </summary>
internal sealed class HeaderlessNavigationViewHandler : NavigationViewHandler
{
    private NavigationView? _nav;
    private long _headerToken;
    private long _backVisibleToken;
    private long _backEnabledToken;
    private bool _posted;

    protected override void ConnectHandler(WinFrame platformView)
    {
        base.ConnectHandler(platformView);
        platformView.Loaded += OnLoaded;
        platformView.Navigated += OnNavigated;
    }

    protected override void DisconnectHandler(WinFrame platformView)
    {
        platformView.Loaded -= OnLoaded;
        platformView.Navigated -= OnNavigated;
        UnhookNavigationView();
        base.DisconnectHandler(platformView);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is WinFrame frame) RequestSuppress(frame);
    }

    private void OnNavigated(object sender, Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        if (sender is WinFrame frame) RequestSuppress(frame);
    }

    private void RequestSuppress(DependencyObject node)
    {
        var nav = FindNavigationView(node);
        if (nav is null) return;
        HookNavigationView(nav);
        Apply(nav);   // immediate, for the steady state
        Post(nav);    // and again after the current navigation/toolbar update settles
    }

    private void HookNavigationView(NavigationView nav)
    {
        if (ReferenceEquals(_nav, nav)) return;
        UnhookNavigationView();
        _nav = nav;
        // Re-assert whenever MAUI's RootNavigationView re-applies the toolbar header or the
        // back-button bindings (RootNavigationView.ToolbarChanged / UpdateHeaderPropertyBinding).
        _headerToken = nav.RegisterPropertyChangedCallback(NavigationView.HeaderProperty, OnNavPropertyMutated);
        _backVisibleToken = nav.RegisterPropertyChangedCallback(NavigationView.IsBackButtonVisibleProperty, OnNavPropertyMutated);
        _backEnabledToken = nav.RegisterPropertyChangedCallback(NavigationView.IsBackEnabledProperty, OnNavPropertyMutated);
    }

    private void UnhookNavigationView()
    {
        var nav = _nav;
        _nav = null;
        if (nav is null) return;
        try
        {
            if (_headerToken != 0) nav.UnregisterPropertyChangedCallback(NavigationView.HeaderProperty, _headerToken);
            if (_backVisibleToken != 0) nav.UnregisterPropertyChangedCallback(NavigationView.IsBackButtonVisibleProperty, _backVisibleToken);
            if (_backEnabledToken != 0) nav.UnregisterPropertyChangedCallback(NavigationView.IsBackEnabledProperty, _backEnabledToken);
        }
        catch { }
        _headerToken = _backVisibleToken = _backEnabledToken = 0;
    }

    private void OnNavPropertyMutated(DependencyObject sender, DependencyProperty dp)
    {
        if (sender is NavigationView nav) Post(nav);
    }

    private void Post(NavigationView nav)
    {
        if (_posted) return;
        _posted = true;
        try
        {
            nav.DispatcherQueue.TryEnqueue(() =>
            {
                _posted = false;
                if (ReferenceEquals(_nav, nav)) Apply(nav);
            });
        }
        catch
        {
            _posted = false;
        }
    }

    private void Apply(NavigationView nav)
    {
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
