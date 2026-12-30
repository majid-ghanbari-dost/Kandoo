namespace Kandoo.App;

/// <summary>
/// PO 2026-12-28: the phone does not have to be on Wi-Fi with this computer; any reachable
/// local network works, cable included. The guide line on the page is corrected here.
/// </summary>
public partial class DevicesPage
{
    private const string NetworkGuide =
        "۳. گوشی و این کامپیوتر باید در یک شبکهٔ محلی باشند؛ با وای‌فای یا کابل. اینترنت لازم نیست. برنامهٔ کندو را در گوشی باز کنید و کد را آنجا وارد کنید.";

    protected override void OnHandlerChanged()
    {
        base.OnHandlerChanged();
        AddOperatorNameField();
        CorrectNetworkGuide(this);
    }

    private static void CorrectNetworkGuide(IVisualTreeElement element)
    {
        if (element is Label { Text: { } text } label && text.StartsWith("۳. گوشی", StringComparison.Ordinal))
        {
            label.Text = NetworkGuide;
        }

        foreach (var child in element.GetVisualChildren())
        {
            CorrectNetworkGuide(child);
        }
    }
}
