namespace Kandoo.App;

/// <summary>
/// Shared modal dialog (PO 2026-12-01 §3). One look for every confirmation/alert in the app,
/// both themes, RTL. Replaces DisplayAlert. Semantics preserved: returns true on accept,
/// false on cancel or system back.
/// </summary>
public partial class KandooDialogPage : ContentPage
{
    private readonly TaskCompletionSource<bool> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public KandooDialogPage(string title, string message, string acceptLabel, string? cancelLabel)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        ArgumentException.ThrowIfNullOrWhiteSpace(acceptLabel);

        InitializeComponent();
        TitleLabel.Text = title;
        MessageLabel.Text = message;
        AcceptButton.Text = acceptLabel;
        SemanticProperties.SetDescription(AcceptButton, acceptLabel);
        if (cancelLabel is null)
        {
            CancelButton.IsVisible = false;
        }
        else
        {
            CancelButton.Text = cancelLabel;
            SemanticProperties.SetDescription(CancelButton, cancelLabel);
        }
    }

    public Task<bool> Result => _result.Task;

    private async void OnAcceptClicked(object? sender, EventArgs e)
    {
        _result.TrySetResult(true);
        await Navigation.PopModalAsync();
    }

    private async void OnCancelClicked(object? sender, EventArgs e)
    {
        _result.TrySetResult(false);
        await Navigation.PopModalAsync();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        // System back / programmatic dismiss: never leave the awaiter hanging.
        _result.TrySetResult(false);
    }
}

/// <summary>Shows the shared Kandoo dialog. Usage: <c>await KandooDialog.ShowAsync(this, …)</c>.</summary>
public static class KandooDialog
{
    public static async Task<bool> ShowAsync(
        Page host,
        string title,
        string message,
        string acceptLabel,
        string? cancelLabel = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        var page = new KandooDialogPage(title, message, acceptLabel, cancelLabel);
        await host.Navigation.PushModalAsync(page);
        return await page.Result;
    }
}
