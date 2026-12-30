namespace Kandoo.App;

/// <summary>
/// PO 2026-12-30: a shortcut on the home page carries the same name as the page it opens.
/// </summary>
public partial class MainPage
{
    protected override void OnParentSet()
    {
        base.OnParentSet();
        NameShortcutsAsTheirPages(this);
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
