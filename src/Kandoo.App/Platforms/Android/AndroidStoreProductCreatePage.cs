using System.Security.Cryptography;
using System.Text.Json;

namespace Kandoo.App;

/// <summary>Phone-sized product registration with a durable offline create queue.</summary>
internal sealed class AndroidStoreProductCreatePage : ContentPage
{
    private readonly AndroidStoreProductOutbox _outbox;
    private HubConnectionSettings? _settings;
    private readonly Entry _nameEntry;
    private readonly Entry _priceEntry;
    private readonly Entry _stockEntry;
    private readonly Label _statusLabel;
    private readonly Button _saveButton;

    public AndroidStoreProductCreatePage(
        HubConnectionSettings? settings,
        AndroidStoreProductOutbox outbox)
    {
        _settings = HubConnectionResolver.Resolve(settings) ?? settings;
        _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
        Title = "کالای جدید";
        FlowDirection = FlowDirection.RightToLeft;
        BackgroundColor = StoreSidebarHelper.Cream;

        _nameEntry = CreateEntry("مثلاً بادکنک", Keyboard.Default);
        _priceEntry = CreateEntry("قیمت فروش (ریال)", Keyboard.Numeric);
        _stockEntry = CreateEntry("تعداد در انبار", Keyboard.Numeric);
        _statusLabel = new Label
        {
            FontFamily = "Vazirmatn",
            FontSize = 14,
            TextColor = StoreSidebarHelper.MutedInk
        };
        _saveButton = new Button
        {
            Text = "ثبت کالا",
            FontFamily = "Vazirmatn-Bold",
            FontSize = 16,
            BackgroundColor = StoreSidebarHelper.Green,
            TextColor = Colors.White,
            CornerRadius = 12,
            MinimumHeightRequest = 50
        };
        _saveButton.Clicked += OnSaveClicked;

        var cardContent = new VerticalStackLayout
        {
            Spacing = 12,
            Children =
            {
                CreateField("نام کالا", _nameEntry),
                CreateField("قیمت فروش", _priceEntry),
                CreateField("موجودی اولیه", _stockEntry),
                new Label
                {
                    Text = "اگر Hub قطع باشد، ثبت کالا در صف محلی این فروشگاه ذخیره و پس از اتصال با همان شناسهٔ عملیات همگام می‌شود.",
                    FontFamily = "Vazirmatn",
                    FontSize = 13,
                    TextColor = StoreSidebarHelper.MutedInk
                }
            }
        };
        var card = new Border
        {
            BackgroundColor = Colors.White,
            Stroke = StoreSidebarHelper.DividerCream,
            StrokeThickness = 1,
            Padding = 16,
            Content = cardContent
        };
        StoreSidebarHelper.ApplyRoundedCorners(card, 16);

        var content = new VerticalStackLayout
        {
            Padding = new Thickness(16, 18),
            Spacing = 14,
            Children =
            {
                new Label
                {
                    Text = "کالای جدید",
                    FontFamily = "Vazirmatn-Bold",
                    FontSize = 24,
                    TextColor = StoreSidebarHelper.Ink
                },
                card,
                _saveButton,
                _statusLabel
            }
        };
        Content = new ScrollView { Content = content };
        AndroidStoreOfflineBanner.Attach(this);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        _saveButton.Text = AndroidStoreOfflineBanner.IsOffline()
            ? "ذخیره برای همگام‌سازی"
            : "ثبت کالا";
    }

    private async void OnSaveClicked(object? sender, EventArgs e)
    {
        if (!HubProductEditorDataSource.TryValidateCreateForm(
                _nameEntry.Text,
                _priceEntry.Text,
                _stockEntry.Text,
                purchasePriceText: null,
                tagText: null,
                out var unitPrice,
                out var stockMillis,
                out _,
                out _,
                out var validationError))
        {
            _statusLabel.Text = validationError;
            return;
        }

        var storeId = _settings?.StoreId ?? new SharedTokenFile().Load()?.StoreId ?? Guid.Empty;
        if (storeId == Guid.Empty)
        {
            _statusLabel.Text = "شناسهٔ فروشگاه پیدا نشد؛ ابتدا جفت‌سازی را کامل کنید.";
            return;
        }

        if (_outbox.StoreId != storeId)
        {
            _statusLabel.Text = "شناسهٔ فروشگاه با صف آفلاین یکسان نیست؛ ثبت کالا متوقف شد تا کالا به فروشگاه اشتباه ارسال نشود.";
            return;
        }

        var operationId = $"android-prod-create-{Guid.NewGuid():N}";
        var request = new ProductEditorCreateRequest(
            Name: _nameEntry.Text!.Trim(),
            UnitPriceRials: unitPrice,
            InitialStockMillis: stockMillis,
            OperationId: operationId);

        _saveButton.IsEnabled = false;
        try
        {
            _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
            if (AndroidStoreOfflineBanner.IsOffline() || !HasValidSettings(_settings))
            {
                await QueueAndReturnAsync(request);
                return;
            }

            using var client = new HttpClient();
            var source = new HubProductEditorDataSource(client, _settings!);
            await source.CreateProductDetailedAsync(request);
            _statusLabel.Text = "کالا ثبت شد.";
            await Navigation.PopAsync();
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            if (IsRetryableNetworkFailure(exception))
            {
                await QueueAndReturnAsync(request);
            }
            else
            {
                _statusLabel.Text = $"ثبت کالا ناموفق بود: {exception.Message}";
            }
        }
        catch (Exception exception)
        {
            // Clicked handlers are async void; a last-resort UI error prevents an
            // unexpected I/O or platform exception from terminating the app.
            _statusLabel.Text = $"ثبت کالا ناموفق بود؛ برنامه باز می‌ماند. {exception.Message}";
        }
        finally
        {
            _saveButton.IsEnabled = true;
        }
    }

    private async Task QueueAndReturnAsync(ProductEditorCreateRequest request)
    {
        try
        {
            await _outbox.EnqueueAsync(request);
            _statusLabel.Text = "کالا در صف همگام‌سازی ذخیره شد و پس از اتصال به Hub ثبت می‌شود.";
            await Navigation.PopAsync();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            _statusLabel.Text = $"ذخیرهٔ آفلاین ناموفق بود؛ دادهٔ واردشده هنوز در صف قرار نگرفته است. {exception.Message}";
        }
    }

    private static Entry CreateEntry(string placeholder, Keyboard keyboard) => new()
    {
        Placeholder = placeholder,
        Keyboard = keyboard,
        BackgroundColor = Colors.White,
        TextColor = StoreSidebarHelper.Ink,
        PlaceholderColor = StoreSidebarHelper.MutedInk,
        FontFamily = "Vazirmatn",
        FontSize = 16,
        MinimumHeightRequest = 48
    };

    private static View CreateField(string title, Entry entry) => new VerticalStackLayout
    {
        Spacing = 4,
        Children =
        {
            new Label
            {
                Text = title,
                FontFamily = "Vazirmatn-Bold",
                FontSize = 14,
                TextColor = StoreSidebarHelper.MutedInk
            },
            entry
        }
    };

    private static bool HasValidSettings(HubConnectionSettings? settings) =>
        settings is not null && !string.IsNullOrWhiteSpace(settings.BaseUrl) &&
        settings.StoreId != Guid.Empty && !string.IsNullOrWhiteSpace(settings.SessionToken);

    private static bool IsRetryableNetworkFailure(Exception exception) =>
        (exception is HttpRequestException or TaskCanceledException) ||
        (exception is InvalidOperationException &&
         (exception.Message.Contains("HTTP 5", StringComparison.Ordinal) ||
          exception.Message.Contains("HTTP 408", StringComparison.Ordinal) ||
          exception.Message.Contains("HTTP 429", StringComparison.Ordinal)));

    private static bool IsExpected(Exception exception) => exception is ArgumentException or
        FormatException or HttpRequestException or InvalidOperationException or JsonException or
        TaskCanceledException or CryptographicException;
}
