namespace Kandoo.App;

internal sealed class AndroidStoreMorePage : ContentPage
{
    private readonly HubConnectionSettings? _settings;

    public AndroidStoreMorePage(HubConnectionSettings? settings)
    {
        _settings = HubConnectionResolver.Resolve(settings) ?? settings;
        var menu = new VerticalStackLayout
        {
            Padding = new Thickness(16),
            Spacing = 10
        };

        // PO Android test 2026-12-21: in mode «هردو» the store side needs a visible way to the
        // customer side (and the customer side has «نقش‌ها» / «فروشگاه‌ها» back). Shown first.
        var role = new PreferencesUserProfileStore().Load()?.Role;
        if (role == AppUserRole.Both)
        {
            AddMenuItem(menu, "فاکتورهای من (مشتری)", "رفتن به بخش مشتری و دیدن فاکتورهای خریدهای خودتان", async () =>
                await Navigation.PushModalAsync(new CustomerInvoicesPage()));
        }

        AddMenuItem(menu, "مشتری‌ها", "جست‌وجوی نام و شماره و مشاهدهٔ خرید و طلب", async () =>
            await Navigation.PushAsync(new AndroidStoreCustomersPage(_settings)));
        AddMenuItem(menu, "برگشت فاکتور", "ثبت رویداد برگشت بدون حذف فاکتور اصلی", async () =>
            await Navigation.PushAsync(new AndroidStoreReturnPage(_settings)));
        AddMenuItem(menu, "حسابداری", "فروش، سود، طلب و ارزش موجودی", async () =>
            await Navigation.PushAsync(new AndroidStoreAccountingPage(_settings)));
        AddMenuItem(menu, "فاکتورها", "فهرست فاکتورهای صادرشدهٔ فروشگاه", async () =>
            await Navigation.PushAsync(new InvoicesListPage(_settings)));
        AddMenuItem(menu, "دستگاه‌ها و دسترسی", "مدیریت دستگاه‌های متصل", async () =>
            await Navigation.PushAsync(new DevicesPage(_settings)));
        AddMenuItem(menu, "تنظیمات", "تنظیمات فروشگاه و اتصال به کامپیوتر مرکزی", async () =>
            await Navigation.PushAsync(new SettingsPage(_settings)));
        AddMenuItem(menu, "راهنما", "راهنمای استفاده از برنامه", async () =>
        {
            await KandooDialog.ShowAsync(this, "راهنما", "برای کمک بیشتر با مدیر فروشگاه تماس بگیرید.", "باشه");
        });
        AddMenuItem(menu, "دربارهٔ کندو", $"نسخهٔ {AppInfo.Current.VersionString} ({AppInfo.Current.BuildString})", async () =>
        {
            await KandooDialog.ShowAsync(this, "دربارهٔ کندو", $"نسخهٔ {AppInfo.Current.VersionString} ({AppInfo.Current.BuildString})", "باشه");
        });

        var scroller = new ScrollView { Content = menu };
        Content = AndroidStorePhoneChrome.CreatePhoneRoot(
            this, "بیشتر", scroller, () => _settings, AndroidStoreTab.More);
        AndroidStoreOfflineBanner.Attach(this);
    }

    private static void AddMenuItem(
        VerticalStackLayout menu,
        string title,
        string subtitle,
        Func<Task> onClicked)
    {
        var content = new VerticalStackLayout
        {
            Spacing = 3,
            Children =
            {
                new Label
                {
                    Text = title,
                    FontFamily = "Vazirmatn-Bold",
                    FontSize = 16,
                    TextColor = StoreSidebarHelper.FieldText
                },
                new Label
                {
                    Text = subtitle,
                    FontFamily = "Vazirmatn",
                    FontSize = 12,
                    TextColor = StoreSidebarHelper.SecondaryText
                }
            }
        };
        var card = new Border
        {
            BackgroundColor = StoreSidebarHelper.CardSurface,
            Stroke = StoreSidebarHelper.DividerCream,
            StrokeThickness = 1,
            Padding = new Thickness(16, 12),
            MinimumHeightRequest = 68,
            Content = content
        };
        StoreSidebarHelper.ApplyRoundedCorners(card, 12);
        SemanticProperties.SetDescription(card, $"{title} — {subtitle}");
        card.GestureRecognizers.Add(new TapGestureRecognizer
        {
            Command = new Command(async () => await onClicked())
        });
        menu.Children.Add(card);
    }
}
