namespace Kandoo.App;

/// <summary>
/// PO 2026-12-30: a shortcut on the home page carries the same name as the page it opens. A
/// user with both roles also gets the switch to the customer side at the top of the store home.
/// </summary>
public partial class MainPage
{
    private bool _customerSwitchAdded;

    protected override void OnParentSet()
    {
        base.OnParentSet();
        NameShortcutsAsTheirPages(this);
        AddCustomerSwitch();
    }

    private void AddCustomerSwitch()
    {
        if (_customerSwitchAdded || _profile.Role != AppUserRole.Both ||
            CustomerPanel.Parent is not Layout home)
        {
            return;
        }

        _customerSwitchAdded = true;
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

        foreach (var child in element.GetVisualChildren())
        {
            NameShortcutsAsTheirPages(child);
        }
    }
}
