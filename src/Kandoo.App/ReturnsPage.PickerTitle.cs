namespace Kandoo.App;

/// <summary>
/// PO 2026-12-29 (screen 76): the product picker showed a long sentence over its own value. The
/// field already has a caption beside it.
/// </summary>
public partial class ReturnsPage
{
    protected override void OnParentSet()
    {
        base.OnParentSet();
        CatalogProductPicker.Title = "اختیاری";
    }
}
