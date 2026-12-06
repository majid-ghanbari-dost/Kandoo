namespace Kandoo.App;

/// <summary>
/// Demo-only LAN URL dialog (backlog item 3 «Link customer app to local PHP Cloud in
/// the demo profile (LAN URL setting)», interim per Q-C97-02). MAUI has no
/// Page.DisplayPrompt, so this is a minimal code-only modal: an Entry plus the generic
/// verbs «ذخیره» / «انصراف». It edits api_base_url of kandoo.customer-config.json —
/// the file IS the setting (Decision 47). NOT a product screen; the designed home and
/// copy for a LAN URL setting are subject to Q-C97-02.
/// </summary>
public static class LanUrlPrompt
{
    public static async Task<string?> ShowAsync(INavigation navigation, string initialValue)
    {
        var tcs = new TaskCompletionSource<string?>();
        var entry = new Entry
        {
            Text = initialValue,
            Keyboard = Keyboard.Url,
            HeightRequest = 48,
            BackgroundColor = StoreSidebarHelper.FieldBackground,
            TextColor = StoreSidebarHelper.FieldText,
            PlaceholderColor = StoreSidebarHelper.FieldPlaceholder,
        };

        var save = new Button { Text = "ذخیره" };
        var cancel = new Button { Text = "انصراف" };
        var page = new ContentPage
        {
            BackgroundColor = StoreSidebarHelper.CardSurface,
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(24),
                Spacing = 12,
                Children =
                {
                    new Label { Text = "LAN URL (دمو)", FontAttributes = FontAttributes.Bold, FontSize = 18, TextColor = StoreSidebarHelper.FieldText },
                    new Label { Text = CustomerLocalConfig.FileName, FontSize = 12, TextColor = StoreSidebarHelper.SecondaryText },
                    entry,
                    save,
                    cancel,
                },
            },
        };

        save.Clicked += async (sender, args) =>
        {
            tcs.TrySetResult(entry.Text);
            await navigation.PopModalAsync();
        };
        cancel.Clicked += async (sender, args) =>
        {
            tcs.TrySetResult(null);
            await navigation.PopModalAsync();
        };

        await navigation.PushModalAsync(page);
        return await tcs.Task;
    }
}
