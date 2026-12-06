namespace Kandoo.App;

/// <summary>
/// Shared toast (PO 2026-12-01 §3). The one dark/inverted chip used for brief, transient
/// confirmations in both themes. Shown as a transparent modal (the app has no per-page overlay
/// host, and Dialog already owns the "blocking" pattern — this one is the lightweight case).
/// Added as a shared component; all current silent-style actions already report through
/// labels/button state, so no call site is forced — wire it where a label is not honest feedback.
/// </summary>
public partial class KandooToastPage : ContentPage
{
    public KandooToastPage(string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        InitializeComponent();
        MessageLabel.Text = message;
        SemanticProperties.SetDescription(MessageLabel, message);
    }

    public async Task PresentAsync(int milliseconds = 2500)
    {
        await ToastBorder.FadeTo(1, 150, Easing.CubicOut);
        await Task.Delay(milliseconds);
        await ToastBorder.FadeTo(0, 200, Easing.CubicIn);
    }
}

/// <summary>Shows the shared toast. Usage: <c>await KandooToast.ShowAsync(this, "…")</c>.</summary>
public static class KandooToast
{
    public static async Task ShowAsync(Page host, string message, int milliseconds = 2500)
    {
        ArgumentNullException.ThrowIfNull(host);
        var page = new KandooToastPage(message);
        await host.Navigation.PushModalAsync(page);
        await page.PresentAsync(milliseconds);
        await host.Navigation.PopModalAsync();
    }
}
