namespace Kandoo.App;

/// <summary>
/// PO 2026-12-31 (screens 33-35): a user with both roles had a button to reach the customer
/// side but only «بازگشت» to leave it. The bottom bar now has its own «بخش فروشگاه» tab.
/// </summary>
public partial class CustomerInvoicesPage
{
    private bool _storeTabAdded;

    protected override void OnHandlerChanged()
    {
        base.OnHandlerChanged();
        if (_storeTabAdded || new PreferencesUserProfileStore().Load()?.Role != AppUserRole.Both ||
            FindBottomBar(this) is not { } bar)
        {
            return;
        }

        _storeTabAdded = true;
        var tab = new VerticalStackLayout { Spacing = 2 };
        tab.Children.Add(new Label { Text = "⌂", FontSize = 22, HorizontalTextAlignment = TextAlignment.Center });
        tab.Children.Add(new Label
        {
            Text = "بخش فروشگاه",
            Style = KandooStyles.Find(this, "NavLabelStyle"),
            HorizontalTextAlignment = TextAlignment.Center
        });
        SemanticProperties.SetDescription(tab, "بازگشت به بخش فروشگاه");
        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) => await OpenStoreSideAsync();
        tab.GestureRecognizers.Add(tap);

        bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        Grid.SetColumn(tab, bar.ColumnDefinitions.Count - 1);
        bar.Children.Add(tab);
    }

    private async Task OpenStoreSideAsync()
    {
        if (Navigation.ModalStack.Count > 0)
        {
            await Navigation.PopModalAsync();
            return;
        }

        var profiles = new PreferencesUserProfileStore();
        if (profiles.Load() is { } profile)
        {
            Application.Current!.MainPage = RoleStartPages.Create(profile, profiles);
        }
    }

    private static Grid? FindBottomBar(IVisualTreeElement element)
    {
        if (element is Grid { ColumnDefinitions.Count: 3 } grid &&
            grid.Children.OfType<IVisualTreeElement>().Any(HasRolesCaption))
        {
            return grid;
        }

        return element.GetVisualChildren().Select(FindBottomBar).FirstOrDefault(found => found is not null);
    }

    private static bool HasRolesCaption(IVisualTreeElement element) =>
        element is Label { Text: "نقش‌ها" } || element.GetVisualChildren().Any(HasRolesCaption);
}
