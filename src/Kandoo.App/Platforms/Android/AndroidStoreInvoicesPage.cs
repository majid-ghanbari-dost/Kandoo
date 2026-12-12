namespace Kandoo.App;

/// <summary>
/// Phone route for the invoices-list entry in More. The Hub list endpoint is not
/// available yet, so this screen deliberately shows an honest empty/unavailable state
/// rather than fabricated invoice rows. The More page remains on the parent stack.
/// </summary>
internal sealed class AndroidStoreInvoicesPage : ContentPage
{
    public AndroidStoreInvoicesPage(HubConnectionSettings? settings)
    {
        var dark = KandooTheme.Current() == AppTheme.Dark;
        var ink = dark ? Color.FromArgb("#F4EBDD") : StoreSidebarHelper.Ink;
        var mutedInk = dark ? Color.FromArgb("#B9AC93") : StoreSidebarHelper.MutedInk;
        var status = new Label
        {
            Text = "فهرست فاکتورها در حال حاضر از سرویس فروشگاه پشتیبانی نمی‌شود.",
            FontFamily = "Vazirmatn",
            FontSize = 14,
            TextColor = mutedInk,
            LineBreakMode = LineBreakMode.WordWrap
        };
        var emptyTitle = new Label
        {
            Text = "فاکتوری برای نمایش در دسترس نیست",
            FontFamily = "Vazirmatn-Bold",
            FontSize = 17,
            TextColor = ink,
            HorizontalTextAlignment = TextAlignment.Center
        };
        var emptyBody = new Label
        {
            Text = "پس از فراهم شدن فهرست فاکتورها، وضعیت و جزئیات هر فاکتور در این بخش نمایش داده می‌شود.",
            FontFamily = "Vazirmatn",
            FontSize = 13,
            TextColor = mutedInk,
            HorizontalTextAlignment = TextAlignment.Center
        };
        var emptyCard = new Border
        {
            BackgroundColor = dark ? Color.FromArgb("#2A221C") : Colors.White,
            Stroke = dark ? Color.FromArgb("#3D3225") : StoreSidebarHelper.DividerCream,
            StrokeThickness = 1,
            Padding = 22,
            Content = new VerticalStackLayout
            {
                Spacing = 8,
                HorizontalOptions = LayoutOptions.Fill,
                Children = { emptyTitle, emptyBody }
            }
        };
        StoreSidebarHelper.ApplyRoundedCorners(emptyCard, 14);

        var content = new VerticalStackLayout
        {
            Padding = new Thickness(16, 18),
            Spacing = 14,
            Children = { status, emptyCard }
        };
        Content = AndroidStorePhoneChrome.CreatePhoneRoot(
            this,
            "فاکتورها",
            new ScrollView { Content = content },
            () => settings,
            AndroidStoreTab.More);
        AndroidStoreOfflineBanner.Attach(this);
    }
}
