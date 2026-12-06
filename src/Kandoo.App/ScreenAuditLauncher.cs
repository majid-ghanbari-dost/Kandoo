using Kandoo.App.Logic;

namespace Kandoo.App;

/// <summary>
/// Materialises the page for a screen name requested by the CI screenshot harness (M-027 §1).
/// </summary>
/// <remarks>
/// This is the MAUI half of <see cref="ScreenAuditPlan"/>: the plan decides WHICH page a name means (and
/// is unit-tested), this class only builds it. Kept out of <c>App.xaml.cs</c> so the startup file stays
/// readable and so each page's own constructor signature is used rather than a reflective lookup.
///
/// The screens that need Hub data (products, customers, invoices, review queue, devices) are created
/// exactly as the app creates them on navigation: their own <c>OnAppearing</c> loads through the Hub and
/// the shared error component, so a capture of a failing screen shows the real store-facing error — the
/// audit cannot accidentally photograph a fixture that no owner would ever see.
/// </remarks>
public static class ScreenAuditLauncher
{
    /// <summary>
    /// Builds the page for <paramref name="requested"/>, or returns null when the name is unknown so the
    /// caller can fall back to the normal start screen.
    /// </summary>
    public static Page? Create(string? requested, LocalUserProfile profile, IUserProfileStore profiles)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(profiles);

        var settings = HubConnectionResolver.Resolve();
        return ScreenAuditPlan.ResolveScreenName(requested) switch
        {
            "Main" => new MainPage(profile, profiles),
            "Products" => new ProductsPage(settings),
            "Product" => new ProductEditorPage(settings),
            "Customers" => new CustomersPage(settings),
            "Invoices" => new InvoicesListPage(settings),
            "Invoice" => new CreateInvoicePage(settings),
            "Review" => StoreSidebarHelper.CreateReviewPage(settings),
            "Devices" => new DevicesPage(settings),
            "Settings" => new SettingsPage(settings),
            "Accounting" => new AccountingPage(settings),
            "Receivables" => new ReceivablesPage(settings),
            "States" => new StatesPage(settings),
            "Returns" => new ReturnsPage(settings),
            _ => null
        };
    }

    /// <summary>
    /// Scrolls the page to its end when the harness asked for it (M-027 §1: "every page scrolled to its
    /// end"). Runs after the page has been laid out, because a ScrollView only knows its content height
    /// once its children are measured. Returns true when a scroll actually happened, so the harness logs
    /// a page that has nothing to scroll instead of silently capturing the same frame twice.
    /// </summary>
    public static bool ScrollToEnd(VisualElement? page)
    {
        if (page is null)
        {
            return false;
        }

        var scroll = FindScrollView(page);
        if (scroll is null)
        {
            return false;
        }

        // The last element at the end of a ScrollView: ScrollToAsync positions it just past the last
        // pixel of content, which is what "the end of the page" means for a capture.
        var content = scroll.Content as Element;
        var last = content is null ? null : Descendants(content).LastOrDefault();
        if (last is null)
        {
            return false;
        }

        _ = scroll.ScrollToAsync(last, ScrollToPosition.End, animated: false);
        return true;
    }

    // The public visual-tree interface: Element.LogicalChildren is protected and cannot be read from
    // here, while this is the same walk the platform performs (and is what a ScrollView's content is
    // reachable through).
    private static ScrollView? FindScrollView(Element element) =>
        Descendants(element).OfType<ScrollView>().FirstOrDefault();

    private static IEnumerable<Element> Descendants(Element parent)
    {
        if (parent is not IVisualTreeElement visual)
        {
            yield break;
        }

        foreach (var child in visual.GetVisualChildren().OfType<Element>())
        {
            yield return child;
            foreach (var grandchild in Descendants(child))
            {
                yield return grandchild;
            }
        }
    }
}
