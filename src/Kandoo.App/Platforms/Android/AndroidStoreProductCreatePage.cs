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
    private readonly Entry _tagEntry;
    private readonly Entry _barcodeEntry;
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
        BackgroundColor = StoreSidebarHelper.PageSurface;

        _nameEntry = CreateEntry("مثلاً بادکنک", Keyboard.Default);
        _typeEntry = CreateEntry("کرومی", Keyboard.Default);
        _colorEntry = CreateEntry("سبز", Keyboard.Default);
        _priceEntry = CreateEntry("۰", Keyboard.Numeric);
        _purchasePriceEntry = CreateEntry("اختیاری", Keyboard.Numeric);
        _stockEntry = CreateEntry("۰", Keyboard.Numeric);
        _tagEntry = CreateEntry("خودکار", Keyboard.Numeric);
        // M-028 §4: barcode is a text field labelled for scanner-or-type entry; Enter
        // completes the field and must NOT submit the form (the save button submits).
        _barcodeEntry = CreateEntry("اختیاری", Keyboard.Default);
        _barcodeEntry.ReturnType = ReturnType.Next;
        _barcodeEntry.Completed += (_, _) => _barcodeEntry.Unfocus();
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
            TextColor = StoreSidebarHelper.SecondaryText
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

        var typeAndColor = CreateTwoColumnRow(
            CreateField("نوع", _typeEntry),
            CreateField("رنگ", _colorEntry));
        var saleAndPurchase = CreateTwoColumnRow(
            CreateField("قیمت فروش", _priceEntry),
            CreateField("قیمت خرید", _purchasePriceEntry));
        var stockAndTag = CreateTwoColumnRow(
            CreateField("تعداد در انبار", _stockEntry),
            CreateField("تگ رقمی", _tagEntry));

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
                stockAndTag,
                // M-028 §4 ruled label (scanner or typing), plain text field:
                CreateField("بارکد (با بارکدخوان وارد کنید یا تایپ کنید)", _barcodeEntry)
            }
        };
        var card = new Border
        {
            BackgroundColor = StoreSidebarHelper.CardSurface,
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
                // M-028 §1: brand logo in the phone app header (D-N, never redrawn).
                AndroidStorePhoneChrome.CreateBrandLogo(),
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
                            TextColor = StoreSidebarHelper.FieldText
                        },
                        new Label
                        {
                            Text = "کالا را ریز کنید",
                            FontFamily = "Vazirmatn",
                            FontSize = 13,
                            TextColor = StoreSidebarHelper.SecondaryText
                        }
                    }
                },
                card,
                _saveButton,
                _statusLabel
            }
        };
        Content = new ScrollView { Content = content };
        KandooTopBar.Attach(this);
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
                _tagEntry.Text,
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
            // M-028 §3: identity fields normalise (trim, ي/ك→ی/ک, digits) before submit;
            // price/qty/tag/barcode/groups are not identity — barcode stays verbatim.
            Name: ProductIdentityNormalizer.Normalize(_nameEntry.Text),
            UnitPriceRials: unitPrice,
            InitialStockMillis: stockMillis,
            Type: NullIfWhiteSpace(ProductIdentityNormalizer.Normalize(_typeEntry.Text)),
            Color: NullIfWhiteSpace(ProductIdentityNormalizer.Normalize(_colorEntry.Text)),
            PurchasePriceRials: purchasePrice,
            ProductTagNumber: productTagNumber,
            GroupId: SelectedGroupId(),
            Barcode: NullIfWhiteSpace(_barcodeEntry.Text?.Trim()),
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
            var outcome = await AndroidStoreProductCreateFlow.SubmitAsync(
                request,
                submittedRequest => source.CreateProductDetailedAsync(submittedRequest),
                warning => ConfirmDuplicateAsync(warning));
            if (outcome.DeclinedWarning is not null)
            {
                _statusLabel.Text = outcome.DeclinedWarning.Message;
                return;
            }

            if (outcome.Created is null)
            {
                _statusLabel.Text = "پاسخی از Hub دریافت نشد؛ ثبت کالا تأیید نشده است.";
                return;
            }

            _statusLabel.Text = "کالا ثبت شد.";
            await Navigation.PopAsync();
        }
        catch (AndroidStoreProductCreateRetryException retry)
        {
            await QueueAndReturnAsync(retry.RequestToQueue);
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _statusLabel.Text = $"ثبت کالا ناموفق بود: {exception.Message}";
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

    /// <summary>
    /// M-028 §3: a duplicate product shows «این کالا قبلاً ثبت شده» with an edit button.
    /// «ویرایش» takes the operator to the catalog (the existing product) and cancels the
    /// create; «ثبت به‌عنوان کالای جدید» acknowledges the warning and force-creates.
    /// </summary>
    private async Task<bool> ConfirmDuplicateAsync(ProductNearDuplicateException warning)
    {
        var edit = await DisplayAlert(
            "این کالا قبلاً ثبت شده",
            $"{warning.Message}\nبرای ویرایش کالای موجود «ویرایش» را بزنید؛ اگر کالا واقعاً مجزاست «ثبت به‌عنوان کالای جدید» را انتخاب کنید.",
            "ویرایش",
            "ثبت به‌عنوان کالای جدید");
        if (edit)
        {
            await Navigation.PopAsync();
            return false;
        }

        return true;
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

    private static Grid CreateTwoColumnRow(View first, View second)
    {
        var row = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star)
            },
            ColumnSpacing = 8
        };
        row.Add(first, 0, 0);
        row.Add(second, 1, 0);
        return row;
    }

    private static Picker CreatePicker(string title) => new()
    {
        Title = title,
        BackgroundColor = StoreSidebarHelper.FieldBackground,
        TextColor = StoreSidebarHelper.FieldText,
        FontFamily = "Vazirmatn",
        FontSize = 16,
        MinimumHeightRequest = 48
    };

    private static Entry CreateEntry(string placeholder, Keyboard keyboard) => new()
    {
        Placeholder = placeholder,
        Keyboard = keyboard,
        BackgroundColor = StoreSidebarHelper.FieldBackground,
        TextColor = StoreSidebarHelper.FieldText,
        PlaceholderColor = StoreSidebarHelper.FieldPlaceholder,
        FontFamily = "Vazirmatn",
        FontSize = 16,
        MinimumHeightRequest = 48
    };

    private static View CreateField(string title, View input) => new VerticalStackLayout
    {
        Spacing = 4,
        Children =
        {
            new Label
            {
                Text = title,
                FontFamily = "Vazirmatn-Bold",
                FontSize = 14,
                TextColor = StoreSidebarHelper.SecondaryText
            },
            input
        }
    };

    private static bool HasValidSettings(HubConnectionSettings? settings) =>
        settings is not null && !string.IsNullOrWhiteSpace(settings.BaseUrl) &&
        settings.StoreId != Guid.Empty && !string.IsNullOrWhiteSpace(settings.SessionToken);

    private static bool IsExpected(Exception exception) => exception is ArgumentException or
        FormatException or HttpRequestException or InvalidOperationException or JsonException or
        TaskCanceledException or CryptographicException;
}
