namespace Kandoo.App;

/// <summary>
/// PO 2026-12-30/31: a shortcut on the home page carries the same name as the page it opens.
/// On the phone the top of the store home offers «نقش‌ها». The customer side is reached from
/// the customer card lower on the page, so it has no second button at the top.
/// </summary>
public partial class MainPage
{
    private bool _roleSwitchAdded;
    private bool _emptyTextWatched;

    protected override void OnParentSet()
    {
        base.OnParentSet();
        NameShortcutsAsTheirPages(this);
        WatchEmptyText();
        AddRoleSwitch();
    }

    private void WatchEmptyText()
    {
        if (_emptyTextWatched)
        {
            return;
        }

        _emptyTextWatched = true;
        // The empty-state sentence is written after the queue loads, later than the first naming.
        EmptySubtitleLabel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == Label.TextProperty.PropertyName)
            {
                NameShortcutsAsTheirPages(EmptySubtitleLabel);
            }
        };
    }

    private void AddRoleSwitch()
    {
        if (_roleSwitchAdded || DeviceInfo.Platform != DevicePlatform.Android ||
            CustomerPanel.Parent is not Layout home)
        {
            return;
        }

        _roleSwitchAdded = true;
        var roles = new Button
        {
            Text = "نقش‌ها (تغییر فروشگاه، مشتری یا هر دو)",
            Style = KandooStyles.Find(this, "SecondaryButtonStyle"),
            HorizontalOptions = LayoutOptions.Start
        };
        roles.Clicked += async (_, _) =>
            await Navigation.PushModalAsync(new RoleSelectionPage(_profiles, _profiles.Load() ?? _profile));
        home.Children.Insert(0, roles);
    }

    private static void NameShortcutsAsTheirPages(IVisualTreeElement element)
    {
        if (element is Button button)
        {
            button.Text = button.Text switch
            {
                "ساخت فاکتور" => "صدور فاکتور",
                "ویرایش محصول" => "کالاها",
                "مشتریان" => "مشتری‌ها",
                var other => other,
            };
        }
        else if (element is Label { Text: { } text } label && text.Contains("«ساخت فاکتور»", StringComparison.Ordinal))
        {
            label.Text = text.Replace("«ساخت فاکتور»", "«صدور فاکتور»", StringComparison.Ordinal);
        }

        foreach (var child in element.GetVisualChildren())
        {
            NameShortcutsAsTheirPages(child);
        }
    }
}
