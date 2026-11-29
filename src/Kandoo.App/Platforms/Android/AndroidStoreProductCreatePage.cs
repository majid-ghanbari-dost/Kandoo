using System.Security.Cryptography;
using System.Text.Json;

namespace Kandoo.App;

/// <summary>Phone-sized product registration with a durable offline create queue.</summary>
internal sealed class AndroidStoreProductCreatePage : ContentPage
{
    private readonly AndroidStoreProductOutbox _outbox;
    private readonly HttpClient _httpClient = new();
    private HubConnectionSettings? _settings;
    private readonly Entry _nameEntry;
    private readonly Entry _typeEntry;
    private readonly Entry _colorEntry;
    private readonly Entry _priceEntry;
    private readonly Entry _purchasePriceEntry;
    private readonly Entry _stockEntry;
    private readonly Picker _groupPicker;
    private readonly Picker _subGroupPicker;
    private readonly Label _statusLabel;
    private IReadOnlyList<GroupOption> _allGroups = Array.Empty<GroupOption>();
    private IReadOnlyList<GroupOption> _rootGroups = Array.Empty<GroupOption>();
    private IReadOnlyList<GroupOption> _subGroups = Array.Empty<GroupOption>();
    private bool _groupsLoaded;
    private readonly Button _saveButton;

    public AndroidStoreProductCreatePage(
        HubConnectionSettings? settings,
        AndroidStoreProductOutbox outbox)
    {
        _settings = HubConnectionResolver.Resolve(settings) ?? settings;
        _httpClient.Timeout = TimeSpan.FromSeconds(8);
        _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
        Title = "کالای جدید";
        FlowDirection = FlowDirection.RightToLeft;
        BackgroundColor = StoreSidebarHelper.Cream;

        _nameEntry = CreateEntry("مثلاً بادکنک", Keyboard.Default);
        _typeEntry = CreateEntry("کرومی", Keyboard.Default);
        _colorEntry = CreateEntry("سبز", Keyboard.Default);
        _priceEntry = CreateEntry("۰", Keyboard.Numeric);
        _purchasePriceEntry = CreateEntry("اختیاری", Keyboard.Numeric);
        _stockEntry = CreateEntry("۰", Keyboard.Numeric);
        _groupPicker = CreatePicker("انتخاب گروه");
        _subGroupPicker = CreatePicker("انتخاب زیرگروه");
        _groupPicker.Items.Add("بدون گروه");
        _groupPicker.SelectedIndex = 0;
        _subGroupPicker.Items.Add("بدون زیرگروه");
        _subGroupPicker.SelectedIndex = 0;
        _subGroupPicker.IsEnabled = false;
        _groupPicker.SelectedIndexChanged += (_, _) => PopulateSubGroups();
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

        var typeAndColor = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star)
            },
            ColumnSpacing = 8,
            Children =
            {
                CreateField("نوع", _typeEntry),
                CreateField("رنگ", _colorEntry)
            }
        };
        Grid.SetColumn(typeAndColor.Children[1], 1);

        var saleAndPurchase = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star)
            },
            ColumnSpacing = 8,
            Children =
            {
                CreateField("قیمت فروش", _priceEntry),
                CreateField("قیمت خرید", _purchasePriceEntry)
            }
        };
        Grid.SetColumn(saleAndPurchase.Children[1], 1);

        var stockAndTag = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star)
            },
            ColumnSpacing = 8,
            Children =
            {
                CreateField("تعداد در انبار", _stockEntry),
                CreateField("تگ رقمی", new Label
                {
                    Text = "خودکار",
                    FontFamily = "Vazirmatn",
                    FontSize = 16,
                    TextColor = StoreSidebarHelper.Ink,
                    VerticalTextAlignment = TextAlignment.Center,
                    HeightRequest = 48
                })
            }
        };
        Grid.SetColumn(stockAndTag.Children[1], 1);

        var cardContent = new VerticalStackLayout
        {
            Spacing = 12,
            Children =
            {
                CreateField("نام کالا", _nameEntry),
                CreateField("گروه / زیرگروه (اختیاری)", _groupPicker),
                CreateField("زیرگروه", _subGroupPicker),
                typeAndColor,
                saleAndPurchase,
                stockAndTag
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
                new VerticalStackLayout
                {
                    Spacing = 2,
                    Children =
                    {
                        new Label
                        {
                            Text = "کالای جدید",
                            FontFamily = "Vazirmatn-Bold",
                            FontSize = 24,
                            TextColor = StoreSidebarHelper.Ink
                        },
                        new Label
                        {
                            Text = "کالا را ریز کنید",
                            FontFamily = "Vazirmatn",
                            FontSize = 13,
                            TextColor = StoreSidebarHelper.MutedInk
                        }
                    }
                },
                card,
                _saveButton,
                _statusLabel
            }
        };
        Content = new ScrollView { Content = content };
        AndroidStoreOfflineBanner.Attach(this);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        _saveButton.Text = AndroidStoreOfflineBanner.IsOffline()
            ? "ذخیره برای همگام‌سازی"
            : "ثبت کالا";

        if (!_groupsLoaded && !AndroidStoreOfflineBanner.IsOffline() && HasValidSettings(_settings))
        {
            await LoadGroupsAsync();
        }
    }

    private async void OnSaveClicked(object? sender, EventArgs e)
    {
        if (!HubProductEditorDataSource.TryValidateCreateForm(
                _nameEntry.Text,
                _priceEntry.Text,
                _stockEntry.Text,
                _purchasePriceEntry.Text,
                tagText: null,
                out var unitPrice,
                out var stockMillis,
                out var purchasePrice,
                out var productTagNumber,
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
            Type: NullIfWhiteSpace(_typeEntry.Text),
            Color: NullIfWhiteSpace(_colorEntry.Text),
            PurchasePriceRials: purchasePrice,
            ProductTagNumber: productTagNumber,
            GroupId: SelectedGroupId(),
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

            var source = new HubProductEditorDataSource(_httpClient, _settings!);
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

    private async Task LoadGroupsAsync()
    {
        try
        {
            var source = new HubProductEditorDataSource(_httpClient, _settings!);
            _allGroups = await source.LoadGroupOptionsAsync();
            _rootGroups = HubProductEditorDataSource.FilterRootGroups(_allGroups);
            _groupsLoaded = true;
            _groupPicker.Items.Clear();
            _groupPicker.Items.Add("بدون گروه");
            foreach (var group in _rootGroups)
            {
                _groupPicker.Items.Add(group.LeafName);
            }
            _groupPicker.SelectedIndex = 0;
            PopulateSubGroups();
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            // Group selection is optional; the product form remains usable without it.
        }
    }

    private void PopulateSubGroups()
    {
        var root = _groupPicker.SelectedIndex > 0 && _groupPicker.SelectedIndex <= _rootGroups.Count
            ? _rootGroups[_groupPicker.SelectedIndex - 1]
            : null;
        _subGroups = HubProductEditorDataSource.FilterSubGroups(_allGroups, root?.GroupId);

        _subGroupPicker.Items.Clear();
        _subGroupPicker.Items.Add("بدون زیرگروه");
        foreach (var group in _subGroups)
        {
            _subGroupPicker.Items.Add(group.LeafName);
        }
        _subGroupPicker.SelectedIndex = 0;
        _subGroupPicker.IsEnabled = _subGroups.Count > 0;
    }

    private string? SelectedGroupId()
    {
        if (_groupPicker.SelectedIndex <= 0 || _groupPicker.SelectedIndex > _rootGroups.Count)
        {
            return null;
        }

        var root = _rootGroups[_groupPicker.SelectedIndex - 1];
        return _subGroupPicker.SelectedIndex > 0 && _subGroupPicker.SelectedIndex <= _subGroups.Count
            ? _subGroups[_subGroupPicker.SelectedIndex - 1].GroupId
            : root.GroupId;
    }

    private static string? NullIfWhiteSpace(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static Picker CreatePicker(string title) => new()
    {
        Title = title,
        BackgroundColor = Colors.White,
        TextColor = StoreSidebarHelper.Ink,
        FontFamily = "Vazirmatn",
        FontSize = 16,
        MinimumHeightRequest = 48
    };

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
