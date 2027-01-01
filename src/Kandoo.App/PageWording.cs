namespace Kandoo.App;

/// <summary>PO 2026-12-30 (screen 83): the product's «تگ رقمی» is called «کد رقمی».</summary>
internal static class PageWording
{
    public static void Apply(Page? page)
    {
        if (page is IVisualTreeElement tree)
        {
            Walk(tree);
        }
    }

    private static void Walk(IVisualTreeElement element)
    {
        switch (element)
        {
            case Label { Text: { } text } label when text.Contains("تگ رقمی", StringComparison.Ordinal):
                label.Text = text.Replace("تگ رقمی", "کد رقمی", StringComparison.Ordinal);
                break;
            case Entry { Placeholder: "تگ" } entry:
                entry.Placeholder = "کد";
                break;
        }

        foreach (var child in element.GetVisualChildren())
        {
            Walk(child);
        }
    }
}
