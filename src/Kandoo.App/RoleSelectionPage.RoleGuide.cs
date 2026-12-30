namespace Kandoo.App;

/// <summary>
/// PO 2026-12-29: what each role gives access to was not stated where the role is chosen.
/// </summary>
public partial class RoleSelectionPage
{
    private bool _rolesExplained;

    protected override void OnParentSet()
    {
        base.OnParentSet();
        if (_rolesExplained || _isWindows)
        {
            return;
        }

        _rolesExplained = true;
        PlatformNoteLabel.Text =
            "فروشگاه: کار با فاکتور و کالا، پس از اتصال به کامپیوتر فروشگاه با کد.\n" +
            "مشتری: دیدن فاکتورهای خودتان، با شماره موبایل و کد پیامکی.\n" +
            "هر دو: برنامه با بخش فروشگاه باز می‌شود و از بالای صفحهٔ اول به بخش مشتری می‌روید.";
    }
}
