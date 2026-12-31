namespace Kandoo.App;

/// <summary>
/// PO 2026-12-30/31: a shortcut on the home page carries the same name as the page it opens.
/// On the phone the store home also offers «نقش‌ها», and a user with both roles gets the
/// switch to the customer side at the top.
/// </summary>
public partial class MainPage
{
    private bool _roleSwitchesAdded;

    protected override void OnParentSet()
    {
        base.OnParentSet();
        NameShortcutsAsTheirPages(this);
        AddRoleSwitches();
    }

    private void AddRoleSwitches()
    {
        if (_roleSwitchesAdded || DeviceInfo.Platform != DevicePlatform.Android ||
            CustomerPanel.Parent is not Layout home)
        {
            return;
        }

        _roleSwitchesAdded = true;
        var roles = new Button
        {
            Text = "نقش‌ها (تغییر فروشگاه، مشتری یا هر دو)",
            Style = KandooStyles.Find(this, "SecondaryButtonStyle"),
            HorizontalOptions = LayoutOptions.Start
        };
        roles.Clicked += async (_, _) =>
            await Navigation.PushModalAsync(new RoleSelectionPage(_profiles, _profiles.Load() ?? _profile));
        home.Children.Insert(0, roles);

        if (_profile.Role != AppUserRole.Both)
        {
            return;
        }

        var open = new Button
        {
            Text = "رفتن به بخش مشتری (فاکتورهای من)",
            Style = KandooStyles.Find(this, "SecondaryButtonStyle"),
            HorizontalOptions = LayoutOptions.Start
        };
        open.Clicked += (_, _) => CustomerInvoicesButton.SendClicked();
        home.Children.Insert(0, new Label { Text = "اکنون در بخش فروشگاه هستید." });
        home.Children.Insert(1, open);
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
