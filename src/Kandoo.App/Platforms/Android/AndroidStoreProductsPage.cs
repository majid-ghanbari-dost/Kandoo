using System.Collections.ObjectModel;
using System.Security.Cryptography;
using System.Text.Json;
using Kandoo.App.Logic;
using Microsoft.Maui.Networking;
using Microsoft.Maui.Storage;

namespace Kandoo.App;

/// <summary>
/// Android store catalog screen. Uses a virtualized CollectionView and keeps a
/// per-store read cache so the catalog remains available when the Hub is offline.
/// </summary>
internal sealed class AndroidStoreProductsPage : ContentPage
{
    private static readonly JsonSerializerOptions CacheJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient = new();
    private readonly AndroidStoreProductOutbox? _outbox;
    private readonly ObservableCollection<ProductRow> _visibleRows = new();
    private readonly Entry _searchEntry;
    private readonly Label _statusLabel;
    private readonly Label _countLabel;
    private readonly Label _emptyLabel;
    private readonly Button _allFilterButton;
    private readonly Button _incompleteFilterButton;
    private readonly CollectionView _productsView;
    private HubConnectionSettings? _settings;
    private IReadOnlyList<ProductRow> _allRows = Array.Empty<ProductRow>();
    private ProductListFilter _activeFilter;
    private bool _isLoading;
    private bool _connectivitySubscribed;
    private bool _initialLoadCompleted;
    private bool _refreshProductsOnReturn;
    private string? _highlightedProductId;
    private string? _restoreVisibleProductId;
    private bool _outboxUnavailable;
    private string? _outboxSyncMessage;
    private int _pendingProductCount;
    private DateTimeOffset? _cachedAt;
    private EventHandler<ConnectivityChangedEventArgs>? _connectivityHandler;

    public AndroidStoreProductsPage(HubConnectionSettings? settings)
    {
        _settings = HubConnectionResolver.Resolve(settings) ?? settings;
        var storeId = ResolveStoreId(_settings);
        _outbox = storeId == Guid.Empty ? null : new AndroidStoreProductOutbox(storeId);
        Title = "کالاها";
        FlowDirection = FlowDirection.RightToLeft;
        BackgroundColor = StoreSidebarHelper.Cream;

        var heading = new Label
        {
            Text = "کالاها",
            FontFamily = "Vazirmatn-Bold",
            FontSize = 24,
            TextColor = StoreSidebarHelper.Ink,
            VerticalOptions = LayoutOptions.Center
        };
        var createButton = CreateButton("کالای جدید", StoreSidebarHelper.Green, Colors.White);
        createButton.Clicked += OnCreateProductClicked;
        var refreshButton = CreateButton("بروزرسانی", StoreSidebarHelper.Honey, StoreSidebarHelper.Ink);
        refreshButton.Clicked += async (_, _) => await LoadProductsAsync();
        var headingGrid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Auto)
            },
            ColumnSpacing = 8
        };
        // M-028 §1: brand logo at the head of the phone app header (D-N, never redrawn).
        headingGrid.Add(AndroidStorePhoneChrome.CreateBrandLogo(), 0, 0);
        headingGrid.Add(heading, 1, 0);
        headingGrid.Add(createButton, 2, 0);
        headingGrid.Add(refreshButton, 3, 0);

        _searchEntry = new Entry
        {
            Placeholder = "جست‌وجو: نام یا کد کالا",
            BackgroundColor = Colors.White,
            TextColor = StoreSidebarHelper.Ink,
            PlaceholderColor = StoreSidebarHelper.MutedInk,
            FontFamily = "Vazirmatn",
            FontSize = 16,
            MinimumHeightRequest = 48,
            ClearButtonVisibility = ClearButtonVisibility.WhileEditing
        };
        _searchEntry.TextChanged += (_, _) => RenderRows();

        _allFilterButton = CreateFilterButton("همه");
        _incompleteFilterButton = CreateFilterButton("قیمت ناقص");
        _allFilterButton.Clicked += (_, _) => SetFilter(ProductListFilter.All);
        _incompleteFilterButton.Clicked += (_, _) => SetFilter(ProductListFilter.IncompletePrice);
        var filters = new HorizontalStackLayout
        {
            Spacing = 8,
            Children = { _allFilterButton, _incompleteFilterButton }
        };

        _statusLabel = new Label
        {
            FontFamily = "Vazirmatn",
            FontSize = 13,
            TextColor = StoreSidebarHelper.MutedInk
        };
        _countLabel = new Label
        {
            FontFamily = "Vazirmatn",
            FontSize = 12,
            TextColor = StoreSidebarHelper.MutedInk
        };
        _emptyLabel = new Label
        {
            Text = "هنوز کالایی در فهرست نیست.",
            FontFamily = "Vazirmatn",
            FontSize = 15,
            TextColor = StoreSidebarHelper.MutedInk,
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalTextAlignment = TextAlignment.Center,
            IsVisible = false
        };
        _productsView = new CollectionView
        {
            ItemsSource = _visibleRows,
            SelectionMode = SelectionMode.None,
            ItemSizingStrategy = ItemSizingStrategy.MeasureAllItems,
            ItemTemplate = CreateProductTemplate(),
            ItemsLayout = new LinearItemsLayout(ItemsLayoutOrientation.Vertical)
            {
                ItemSpacing = 10
            },
            VerticalOptions = LayoutOptions.FillAndExpand
        };
        _productsView.Scrolled += (_, args) =>
        {
            if (args.FirstVisibleItemIndex >= 0 && args.FirstVisibleItemIndex < _visibleRows.Count)
                _restoreVisibleProductId = _visibleRows[args.FirstVisibleItemIndex].ProductId;
        };

        var body = new VerticalStackLayout
        {
            Padding = new Thickness(16, 14),
            Spacing = 12,
            Children = { headingGrid, _searchEntry, filters, _statusLabel, _countLabel }
        };
        var root = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Star),
                new RowDefinition(GridLength.Auto)
            }
        };
        root.Add(body, 0, 0);
        var listHost = new Grid();
        listHost.Add(_productsView);
        listHost.Add(_emptyLabel);
        root.Add(listHost, 0, 1);
        root.Add(AndroidStorePhoneChrome.CreateBottomNavigation(this, () => _settings, AndroidStoreTab.Products, isTopLevel: true), 0, 2);
        Content = root;
        KandooTopBar.Attach(this);
        UpdateFilterButtons();
        AndroidStoreOfflineBanner.Attach(this, LoadProductsAsync);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        _connectivityHandler ??= (_, args) =>
        {
            if (args.NetworkAccess is NetworkAccess.Internet or NetworkAccess.Local or NetworkAccess.ConstrainedInternet)
            {
                MainThread.BeginInvokeOnMainThread(async () => await LoadProductsAsync());
            }
        };
        if (!_connectivitySubscribed)
        {
            Connectivity.Current.ConnectivityChanged += _connectivityHandler;
            _connectivitySubscribed = true;
        }

        if (!_initialLoadCompleted)
        {
            _initialLoadCompleted = true;
            await LoadProductsAsync();
            return;
        }

        // The parent remains mounted beneath the create form, so canceled/back navigation
        // keeps the exact search/filter/scroll state. Only an actual create refreshes data.
        if (_refreshProductsOnReturn)
        {
            _refreshProductsOnReturn = false;
            await LoadProductsAsync();
            await RestoreProductListStateAsync();
        }
    }

    protected override void OnDisappearing()
    {
        if (_connectivityHandler is not null && _connectivitySubscribed)
        {
            Connectivity.Current.ConnectivityChanged -= _connectivityHandler;
            _connectivitySubscribed = false;
        }
        base.OnDisappearing();
    }

    private async Task LoadProductsAsync()
    {
        if (_isLoading)
        {
            return;
        }

        _isLoading = true;
        _statusLabel.Text = "در حال بارگذاری فهرست کالاها…";
        await RefreshOutboxStateAsync();
        try
        {
            if (AndroidStoreOfflineBanner.IsOffline() || !HasValidSettings(_settings))
            {
                AndroidStoreOfflineBanner.SetHubUnavailable(this, true, LoadProductsAsync);
                if (await LoadCachedProductsAsync())
                {
                    _statusLabel.Text = WithOutboxStatus(CachedStatus("نسخهٔ ذخیره‌شدهٔ فهرست کالا نمایش داده می‌شود."));
                    return;
                }

                _allRows = Array.Empty<ProductRow>();
                RenderRows();
                _statusLabel.Text = WithOutboxStatus(AndroidStoreOfflineBanner.IsOffline()
                    ? "آفلاین هستید و هنوز فهرستی برای استفادهٔ آفلاین ذخیره نشده است."
                    : HubServiceMessages.UnavailableMessage);
                return;
            }

            var source = new HubProductDataSource(_httpClient, _settings!);
            _allRows = await source.LoadProductsAsync(groupId: null, query: null, limit: 200);
            AndroidStoreOfflineBanner.SetHubUnavailable(this, false);
            _cachedAt = DateTimeOffset.UtcNow;
            await SaveCachedProductsAsync(_allRows);
            RenderRows();
            _statusLabel.Text = WithOutboxStatus(FormattableString.Invariant($"{_allRows.Count} کالا از سرویس کندو دریافت شد."));
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            StorePageDiagnostics.RecordPageError(nameof(AndroidStoreProductsPage), exception, _settings);
            AndroidStoreOfflineBanner.SetHubUnavailable(this, true, LoadProductsAsync);
            if (await LoadCachedProductsAsync())
            {
                RenderRows();
                _statusLabel.Text = WithOutboxStatus(CachedStatus("سرویس کندو در دسترس نیست؛ نسخهٔ ذخیره‌شدهٔ فهرست نمایش داده می‌شود."));
            }
            else
            {
                _allRows = Array.Empty<ProductRow>();
                RenderRows();
                _statusLabel.Text = WithOutboxStatus("دریافت کالاها ناموفق بود و نسخهٔ ذخیره‌شده‌ای برای نمایش وجود ندارد.");
            }
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void RenderRows()
    {
        var rows = ProductCatalogFilter.Apply(_allRows, _activeFilter, _searchEntry.Text);
        _visibleRows.Clear();
        foreach (var row in rows)
        {
            _visibleRows.Add(row);
        }
        _emptyLabel.IsVisible = rows.Count == 0;
        _productsView.IsVisible = rows.Count > 0;
        _countLabel.Text = FormattableString.Invariant($"{rows.Count} کالا نمایش داده می‌شود.");
    }

    private void SetFilter(ProductListFilter filter)
    {
        _activeFilter = filter;
        UpdateFilterButtons();
        RenderRows();
    }

    private void UpdateFilterButtons()
    {
        StyleFilter(_allFilterButton, _activeFilter == ProductListFilter.All);
        StyleFilter(_incompleteFilterButton, _activeFilter == ProductListFilter.IncompletePrice);
    }

    private void OnProductCreated(ProductEditorCreateResult created)
    {
        _highlightedProductId = created.ProductId;
        _refreshProductsOnReturn = true;
    }

    private async Task RestoreProductListStateAsync()
    {
        await Task.Delay(50); // allow the refreshed virtualized collection to lay out
        var target = _highlightedProductId is not null
            ? _visibleRows.FirstOrDefault(row => row.ProductId == _highlightedProductId)
            : null;
        target ??= _restoreVisibleProductId is null
            ? null
            : _visibleRows.FirstOrDefault(row => row.ProductId == _restoreVisibleProductId);
        if (target is not null)
        {
            _productsView.ScrollTo(
                target,
                position: target.ProductId == _highlightedProductId
                    ? ScrollToPosition.Center
                    : ScrollToPosition.Start,
                animate: false);
        }
    }

    private async void OnCreateProductClicked(object? sender, EventArgs e)
    {
        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        if (_outbox is null)
        {
            await KandooDialog.ShowAsync(this, "جفت‌سازی لازم است", "شناسهٔ فروشگاه پیدا نشد؛ ابتدا جفت‌سازی را کامل کنید.", "متوجه شدم");
            return;
        }

        var editor = new AndroidStoreProductCreatePage(_settings, _outbox, OnProductCreated);
        AndroidStoreOfflineBanner.Attach(editor);
        await Navigation.PushAsync(editor);
    }

    private async Task<bool> LoadCachedProductsAsync()
    {
        var cachePath = GetCachePath();
        if (cachePath is null || !File.Exists(cachePath))
        {
            return false;
        }

        try
        {
            await using var stream = File.OpenRead(cachePath);
            var snapshot = await JsonSerializer.DeserializeAsync<ProductCacheSnapshot>(
                stream, CacheJsonOptions);
            if (snapshot?.Products is null)
            {
                return false;
            }

            _allRows = snapshot.Products;
            _cachedAt = snapshot.SavedAt;
            RenderRows();
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return false;
        }
    }

    private async Task SaveCachedProductsAsync(IReadOnlyList<ProductRow> rows)
    {
        var cachePath = GetCachePath();
        if (cachePath is null)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(cachePath)!);
            var temporaryPath = cachePath + ".tmp";
            var snapshot = new ProductCacheSnapshot(DateTimeOffset.UtcNow, rows.ToArray());
            await using (var stream = File.Create(temporaryPath))
            {
                await JsonSerializer.SerializeAsync(stream, snapshot, CacheJsonOptions);
                await stream.FlushAsync();
            }
            File.Move(temporaryPath, cachePath, overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            // Catalog use remains online if cache storage is unavailable.
        }
    }

    private string CachedStatus(string message) => _cachedAt is DateTimeOffset savedAt
        ? $"{message} آخرین دریافت: {savedAt.ToLocalTime():HH:mm}."
        : message;

    private async Task RefreshOutboxStateAsync()
    {
        _outboxUnavailable = false;
        _outboxSyncMessage = null;
        if (_outbox is null)
        {
            _pendingProductCount = 0;
            return;
        }

        try
        {
            _pendingProductCount = await _outbox.CountAsync();
            if (_pendingProductCount > 0 && !AndroidStoreOfflineBanner.IsOffline() && HasValidSettings(_settings))
            {
                var result = await _outbox.SyncAsync(_settings);
                _pendingProductCount = result.Remaining;
                _outboxUnavailable = result.Error is not null;
                _outboxSyncMessage = result.Error;
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or ArgumentException or InvalidOperationException or HttpRequestException or TaskCanceledException)
        {
            StorePageDiagnostics.RecordPageError(nameof(AndroidStoreProductsPage), exception, _settings);
            _outboxUnavailable = true;
            _outboxSyncMessage = "صف همگام‌سازی بررسی نشد؛ اطلاعات محلی حفظ شده است. دوباره تلاش کنید.";
        }
    }

    private string WithOutboxStatus(string message)
    {
        if (_outboxUnavailable)
        {
            return $"{message} {_outboxSyncMessage ?? "صف همگام‌سازی قابل‌خواندن یا ارسال نبود؛ اطلاعات محلی حفظ شده است."}";
        }
        return _pendingProductCount > 0
            ? $"{message} {_pendingProductCount} کالای جدید در صف همگام‌سازی است."
            : message;
    }

    private string? GetCachePath()
    {
        var storeId = _settings?.StoreId ?? Guid.Empty;
        if (storeId == Guid.Empty)
        {
            storeId = new SharedTokenFile().Load()?.StoreId ?? Guid.Empty;
        }
        return storeId == Guid.Empty
            ? null
            : Path.Combine(FileSystem.AppDataDirectory, $"store-products-{storeId:D}.json");
    }

    private DataTemplate CreateProductTemplate() => new(() =>
    {
        var title = new Label
        {
            FontFamily = "Vazirmatn-Bold",
            FontSize = 17,
            TextColor = StoreSidebarHelper.Ink,
            LineBreakMode = LineBreakMode.TailTruncation
        };
        title.SetBinding(Label.TextProperty, nameof(ProductRow.Name));

        var badgeText = new Label
        {
            FontFamily = "Vazirmatn-Bold",
            FontSize = 12,
            TextColor = StoreSidebarHelper.Review
        };
        badgeText.SetBinding(Label.TextProperty, nameof(ProductRow.StatusBadgeText));

        var heading = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto)
            },
            ColumnSpacing = 8
        };
        heading.Add(title, 0, 0);
        heading.Add(badgeText, 1, 0);

        var detail = new Label
        {
            FontFamily = "Vazirmatn",
            FontSize = 13,
            TextColor = StoreSidebarHelper.MutedInk
        };
        detail.SetBinding(Label.TextProperty, nameof(ProductRow.CodeDisplay), stringFormat: "کد {0}");
        var stock = new Label
        {
            FontFamily = "Vazirmatn",
            FontSize = 13,
            TextColor = StoreSidebarHelper.MutedInk
        };
        stock.SetBinding(Label.TextProperty, nameof(ProductRow.StockDisplay), stringFormat: "موجودی {0}");
        var price = new Label
        {
            FontFamily = "Vazirmatn-Bold",
            FontSize = 16,
            TextColor = StoreSidebarHelper.Green
        };
        price.SetBinding(Label.TextProperty, nameof(ProductRow.TablePriceDisplay));

        var tag = new Label
        {
            FontFamily = "Vazirmatn",
            FontSize = 13,
            TextColor = StoreSidebarHelper.MutedInk
        };
        tag.SetBinding(Label.TextProperty, new Binding(nameof(ProductRow.ProductTagNumber))
        {
            StringFormat = "تگ {0}",
            TargetNullValue = "تگ —"
        });
        var barcode = new Label
        {
            FontFamily = "Vazirmatn",
            FontSize = 13,
            TextColor = StoreSidebarHelper.MutedInk,
            LineBreakMode = LineBreakMode.TailTruncation
        };
        barcode.SetBinding(Label.TextProperty, new Binding(nameof(ProductRow.Barcode))
        {
            StringFormat = "بارکد {0}",
            TargetNullValue = "بارکد —"
        });

        var content = new VerticalStackLayout
        {
            Spacing = 7,
            Children = { heading, detail, tag, barcode, stock, price }
        };
        var card = new Border
        {
            BackgroundColor = Colors.White,
            Stroke = StoreSidebarHelper.DividerCream,
            StrokeThickness = 1,
            Padding = 14,
            Margin = new Thickness(0, 0, 0, 2),
            Content = content
        };
        StoreSidebarHelper.ApplyRoundedCorners(card, 14);
        card.BindingContextChanged += (_, _) =>
        {
            var highlighted = card.BindingContext is ProductRow row &&
                row.ProductId == _highlightedProductId;
            card.Stroke = highlighted ? StoreSidebarHelper.Honey : StoreSidebarHelper.DividerCream;
            card.StrokeThickness = highlighted ? 2 : 1;
        };
        return card;
    });

    private static Button CreateButton(string text, Color background, Color foreground) => new()
    {
        Text = text,
        FontFamily = "Vazirmatn-Bold",
        FontSize = 14,
        BackgroundColor = background,
        TextColor = foreground,
        CornerRadius = 10,
        MinimumHeightRequest = 44,
        Padding = new Thickness(12, 7)
    };

    private static Button CreateFilterButton(string text) => new()
    {
        Text = text,
        FontFamily = "Vazirmatn",
        FontSize = 14,
        BackgroundColor = StoreSidebarHelper.Wax,
        TextColor = StoreSidebarHelper.Ink,
        CornerRadius = 20,
        MinimumHeightRequest = 40,
        Padding = new Thickness(16, 7)
    };

    private static void StyleFilter(Button button, bool selected)
    {
        button.BackgroundColor = selected ? StoreSidebarHelper.Honey : StoreSidebarHelper.Wax;
        button.FontFamily = selected ? "Vazirmatn-Bold" : "Vazirmatn";
    }

    private static Guid ResolveStoreId(HubConnectionSettings? settings) =>
        settings?.StoreId ?? new SharedTokenFile().Load()?.StoreId ?? Guid.Empty;

    private static bool HasValidSettings(HubConnectionSettings? settings) =>
        settings is not null && !string.IsNullOrWhiteSpace(settings.BaseUrl) &&
        settings.StoreId != Guid.Empty && !string.IsNullOrWhiteSpace(settings.SessionToken);

    private static bool IsExpected(Exception exception) => exception is ArgumentException or
        FormatException or HttpRequestException or JsonException or InvalidOperationException or
        TaskCanceledException or CryptographicException;

    private sealed record ProductCacheSnapshot(DateTimeOffset SavedAt, ProductRow[]? Products);
}
