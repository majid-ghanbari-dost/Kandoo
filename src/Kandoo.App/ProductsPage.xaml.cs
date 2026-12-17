using System.Security.Cryptography;
using System.Text.Json;

using Kandoo.App.Logic;

namespace Kandoo.App;

public partial class ProductsPage : ContentPage
{
    private readonly HttpClient _httpClient = StoreSidebarHelper.CreateHubHttpClient();
    private HubConnectionSettings? _settings;
    private IReadOnlyList<ProductRow> _allRows = Array.Empty<ProductRow>();
    private IReadOnlyDictionary<string, string> _groupNamesById = new Dictionary<string, string>(StringComparer.Ordinal);
    private ProductListFilter _activeFilter = ProductListFilter.All;
    private IReadOnlyList<GroupOption> _groups = Array.Empty<GroupOption>();
    private GroupEditorMode _groupEditorMode = GroupEditorMode.None;
    private string? _groupEditorGroupId;
    private string _groupEditorOriginalText = string.Empty;

    // PO-10: the group manager is two independent type-ahead dropdowns (group, then subgroup) and
    // the actions of the current selection. The selection is kept by id across reloads. PO (screen
    // 54): the buttons of the group sit directly under the group field and the buttons of the
    // subgroup directly under the subgroup field, so each action reads as part of its field.
    private SearchableDropdown? _subgroupCombo;
    private VerticalStackLayout? _groupActions;
    private VerticalStackLayout? _subgroupActions;
    private string? _selectedRootId;
    private string? _selectedSubId;

    // PO-01: dark-theme twins of the light chip colours, so a chip takes BOTH its fill and its
    // label from one light/dark pair and the pair follows a runtime theme switch.
    private static readonly Color ChipLightFill = Color.FromArgb("#F5E9C8");
    private static readonly Color ChipDarkFill = Color.FromArgb("#3D3225");
    private static readonly Color ChipLightText = Color.FromArgb("#2B1D0E");
    private static readonly Color ChipDarkText = Color.FromArgb("#F4EBDD");

    private enum GroupEditorMode
    {
        None,
        Rename,
        AddSubgroup
    }
    private string? _lastError;
    // M-031 §2: the row to mark after a save returned here from the editor.
    private static string? _pendingHighlightProductId;
    private string? _highlightProductId;

    /// <summary>Mark the row a save just touched when the list is shown again.</summary>
    public static void RequestHighlight(string? productId) => _pendingHighlightProductId = productId;

    public ProductsPage(HubConnectionSettings? settings = null)
    {
        _settings = HubConnectionResolver.Resolve(settings) ?? settings;
        InitializeComponent();
        StoreSidebarHelper.AttachSidebar(
            this,
            SidebarHost,
            StoreSidebarSection.Products,
            () => _settings);
        StoreSidebarHelper.ApplyRoundedCorners(SearchBorder, 10);
        StoreSidebarHelper.ApplyRoundedCorners(TableCard, 16);
        StoreSidebarHelper.ApplyRoundedCorners(EmptyState, 16);
        StoreSidebarHelper.ApplyRoundedCorners(GroupsPanel, 16);
        StoreSidebarHelper.ApplyRoundedCorners(GroupsCard, 16);
        StoreSidebarHelper.ApplyRoundedCorners(GroupEditorCard, 16);
        StoreSidebarHelper.ApplyRoundedCorners(CreateGroupNameBorder, 8);
        StoreSidebarHelper.ApplyRoundedCorners(GroupEditorNameBorder, 8);

        // PO-01 (screen 38): the «مدیریت گروه‌ها» button had a FIXED cream fill in XAML while its
        // label follows the theme, so in the dark theme it was cream text on a cream button.
        ProductGroupsButton.SetAppThemeColor(Button.BackgroundColorProperty, ChipLightFill, ChipDarkFill);
        ProductGroupsButton.SetAppThemeColor(Button.TextColorProperty, ChipLightText, ChipDarkText);

        UpdateFilterChips();
        StatusLabel.Text = HasValidSettings(_settings)
            ? "آماده بارگذاری کالاها."
            : "تنظیمات اتصال به سرویس کندو یافت نشد؛ ابتدا راه‌اندازی یا جفت‌سازی را انجام دهید.";
        UpdateEmptyState(isEmpty: true, errorMessage: null);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (Application.Current is { } app)
        {
            app.RequestedThemeChanged -= OnThemeChanged;
            app.RequestedThemeChanged += OnThemeChanged;
        }

        _highlightProductId = _pendingHighlightProductId;
        _pendingHighlightProductId = null;
        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        if (HasValidSettings(_settings))
        {
            await LoadFromHubAsync();
        }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        if (Application.Current is { } app)
        {
            app.RequestedThemeChanged -= OnThemeChanged;
        }
    }

    /// <summary>
    /// PO-01 root cause (screen 43): the rows and group rows are built in code with the colours of
    /// the theme that was active WHEN THEY WERE BUILT. After a Moon/Sun switch they kept the old
    /// theme's text colour on the new theme's surface (pale text on white). They are rebuilt on
    /// every theme change.
    /// </summary>
    private void OnThemeChanged(object? sender, AppThemeChangedEventArgs e)
    {
        Dispatcher.Dispatch(() =>
        {
            RenderFilteredRows();
            if (GroupsPanel.IsVisible && _groups.Count > 0)
            {
                RenderGroups();
            }
        });
    }

    private async void OnLoadClicked(object? sender, EventArgs e) => await LoadFromHubAsync();

    private async void OnSearchCompleted(object? sender, EventArgs e) => await LoadFromHubAsync();

    private void OnSearchTextChanged(object? sender, TextChangedEventArgs e) => RenderFilteredRows();

    private void OnFilterAllClicked(object? sender, EventArgs e) => SetFilter(ProductListFilter.All);

    private void OnFilterIncompletePriceClicked(object? sender, EventArgs e) =>
        SetFilter(ProductListFilter.IncompletePrice);

    private void OnFilterUnconfirmedStockClicked(object? sender, EventArgs e) =>
        SetFilter(ProductListFilter.UnconfirmedStock);

    private void OnFilterLowStockClicked(object? sender, EventArgs e) =>
        SetFilter(ProductListFilter.LowStock);

    private async void OnNewProductClicked(object? sender, EventArgs e)
    {
        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        await Navigation.PushAsync(new ProductEditorPage(_settings));
    }

    /// <summary>
    /// M-028 §8: «مدیریت گروه‌ها» opens the panel in this page (there is no separate screen, so the
    /// design-evidence map keeps seeing one products screen). Operator and manager only; a SELLER
    /// device is refused by the Hub and told so in Persian.
    /// </summary>
    private async void OnProductGroupsClicked(object? sender, EventArgs e)
    {
        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        if (!HasValidSettings(_settings))
        {
            StatusLabel.Text = "تنظیمات اتصال به سرویس کندو و نشست دستگاه لازم است.";
            return;
        }

        // PO (screens 51, 53): the panel always opens fresh, never with the previous choices.
        ResetGroupPanel();
        GroupsPanel.IsVisible = true;
        await LoadGroupsAsync();
    }

    /// <summary>
    /// PO (screen 51): closing asks first when something typed was not saved, and a confirmed close
    /// throws that input away. Whatever way the panel closes, the next opening starts empty.
    /// </summary>
    private async void OnCloseGroupsClicked(object? sender, EventArgs e)
    {
        if (GroupPanelHasUnsavedInput())
        {
            var close = await KandooDialog.ShowAsync(
                this,
                "تغییرات ذخیره‌نشده",
                "در مدیریت گروه‌ها مطلبی نوشته‌اید که ذخیره نشده است. با بستن، آن مطلب از بین می‌رود. بسته شود؟",
                "بستن بدون ذخیره",
                "ماندن");
            if (!close)
            {
                return;
            }
        }

        ResetGroupPanel();
        GroupsPanel.IsVisible = false;
    }

    private bool GroupPanelHasUnsavedInput()
    {
        if (CreateGroupRow.IsVisible && !string.IsNullOrWhiteSpace(CreateGroupNameEntry.Text))
        {
            return true;
        }

        return GroupEditorCard.IsVisible &&
            !string.Equals(
                GroupEditorNameEntry.Text?.Trim() ?? string.Empty,
                _groupEditorOriginalText,
                StringComparison.Ordinal);
    }

    /// <summary>Clears every choice and every typed value of the group panel.</summary>
    private void ResetGroupPanel()
    {
        CloseGroupEditor();
        CloseCreateGroupRow();
        _selectedRootId = null;
        _selectedSubId = null;
        GroupsStatusLabel.Text = string.Empty;
    }

    private void OnNewGroupToggleClicked(object? sender, EventArgs e)
    {
        CloseGroupEditor();
        NewGroupToggleButton.IsVisible = false;
        CreateGroupRow.IsVisible = true;
        CreateGroupNameEntry.Text = string.Empty;
        CreateGroupNameEntry.Focus();
    }

    private void OnCancelCreateGroupClicked(object? sender, EventArgs e) => CloseCreateGroupRow();

    private void CloseCreateGroupRow()
    {
        CreateGroupRow.IsVisible = false;
        CreateGroupNameEntry.Text = string.Empty;
        NewGroupToggleButton.IsVisible = true;
    }

    private async void OnImportFromOtherSoftwareClicked(object? sender, EventArgs e)
    {
        await KandooDialog.ShowAsync(
            this,
            "دریافت اطلاعات از نرم‌افزار دیگر",
            "دریافت اطلاعات کالا از نرم‌افزار دیگر کاملاً فقط‌خواندنی است (بدون هیچ تغییری در پایگاه آن نرم‌افزار) و کالاهای دریافتی با علامت «موجودی تأییدنشده» ثبت می‌شوند تا پس از شمارش فیزیکی انبار تأیید شوند. جایگاه صفحهٔ رضایت اتصال زنده ([؟] Q-C93-01) در انتظار تأیید مالک محصول است و فعلاً کشف کپی بکاپ از طریق Kandoo.HolooDiscovery انجام می‌شود.",
            "متوجه شدم");
    }

    private void SetFilter(ProductListFilter filter)
    {
        _activeFilter = filter;
        UpdateFilterChips();
        RenderFilteredRows();
    }

    private void UpdateFilterChips()
    {
        StyleChip(FilterAllChip, _activeFilter == ProductListFilter.All);
        StyleChip(FilterIncompletePriceChip, _activeFilter == ProductListFilter.IncompletePrice);
        StyleChip(FilterUnconfirmedStockChip, _activeFilter == ProductListFilter.UnconfirmedStock);
        StyleChip(FilterLowStockChip, _activeFilter == ProductListFilter.LowStock);
    }

    /// <summary>
    /// PO-01 root cause (screen 38): the chip fill was set in code to the fixed light Wax while the
    /// label (XAML) followed the theme, so in the dark theme every inactive chip was cream text on
    /// a cream fill. Fill and label now come from ONE light/dark pair that follows the theme, and
    /// the active honey chip always carries dark ink (honey is the same in both themes).
    /// </summary>
    private static void StyleChip(Button chip, bool active)
    {
        if (active)
        {
            chip.SetAppThemeColor(Button.BackgroundColorProperty, StoreSidebarHelper.Honey, StoreSidebarHelper.Honey);
            chip.SetAppThemeColor(Button.TextColorProperty, ChipLightText, ChipLightText);
        }
        else
        {
            chip.SetAppThemeColor(Button.BackgroundColorProperty, ChipLightFill, ChipDarkFill);
            chip.SetAppThemeColor(Button.TextColorProperty, ChipLightText, ChipDarkText);
        }

        chip.FontFamily = active ? "Vazirmatn-Bold" : "Vazirmatn";
    }

    private async Task LoadFromHubAsync()
    {
        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        if (!HasValidSettings(_settings))
        {
            StatusLabel.Text = "تنظیمات اتصال به سرویس کندو و نشست دستگاه لازم است.";
            UpdateEmptyState(
                isEmpty: true,
                errorMessage: "تنظیمات سرویس کندو یافت نشد؛ ابتدا راه‌اندازی فروشگاه یا جفت‌سازی را انجام دهید.");
            return;
        }

        LoadButton.IsEnabled = false;
        _lastError = null;
        try
        {
            var source = new HubProductDataSource(_httpClient, _settings!);
            _allRows = await source.LoadAllProductsAsync();
            try
            {
                var editorSource = new HubProductEditorDataSource(_httpClient, _settings!);
                var groups = await editorSource.LoadGroupOptionsAsync();
                var map = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var group in groups)
                {
                    if (!string.IsNullOrWhiteSpace(group.GroupId) && !string.IsNullOrWhiteSpace(group.Name))
                    {
                        map[group.GroupId] = group.Name;
                    }
                }

                _groupNamesById = map;
            }
            catch (Exception ex) when (IsExpected(ex))
            {
                _groupNamesById = new Dictionary<string, string>(StringComparer.Ordinal);
            }

            RenderFilteredRows();
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _lastError = StorePageDiagnostics.RecordPageError(nameof(ProductsPage), exception, _settings);
            _allRows = Array.Empty<ProductRow>();
            ProductItems.Children.Clear();
            var isOffline = exception is HttpRequestException or TaskCanceledException;
            StatusLabel.Text = isOffline ? HubServiceMessages.UnavailableTitle : "خطا در دریافت فهرست کالاها.";
            UpdateEmptyState(isEmpty: true, errorMessage: exception.Message, isHubOffline: isOffline);
        }
        finally
        {
            LoadButton.IsEnabled = true;
        }
    }

    private void RenderFilteredRows()
    {
        var visible = ProductCatalogFilter.Apply(_allRows, _activeFilter, SearchEntry.Text, _groupNamesById);
        ProductItems.Children.Clear();

        View? highlighted = null;
        foreach (var row in visible)
        {
            var view = BuildProductRowView(row);
            ProductItems.Add(view);
            if (_highlightProductId is not null &&
                string.Equals(row.ProductId, _highlightProductId, StringComparison.Ordinal))
            {
                highlighted = view;
            }
        }

        if (highlighted is not null)
        {
            // M-031 §2: coming back from the editor lands ON the row the save touched, not at the
            // top of a rebuilt list.
            Dispatcher.Dispatch(() => _ = BodyScroll.ScrollToAsync(highlighted, ScrollToPosition.Center, animated: false));
        }

        StatusLabel.Text = _allRows.Count == visible.Count
            ? FormattableString.Invariant($"{visible.Count} کالا نمایش داده شد.")
            : FormattableString.Invariant($"{visible.Count} از {_allRows.Count} کالا نمایش داده شد.");

        UpdateEmptyState(isEmpty: visible.Count == 0, errorMessage: null);
    }

    private View BuildProductRowView(ProductRow row)
    {
        var container = new VerticalStackLayout { Spacing = 0 };
        if (_highlightProductId is not null &&
            string.Equals(row.ProductId, _highlightProductId, StringComparison.Ordinal))
        {
            // M-031 §2: the row the operator just created/changed is visible at a glance.
            container.BackgroundColor = KandooTheme.Current() == AppTheme.Dark
                ? Color.FromArgb("#3D3225")
                : Color.FromArgb("#FFF3D0");
            SemanticProperties.SetDescription(container, "کالای تازه ثبت یا ویرایش‌شده");
        }

        container.Add(new BoxView
        {
            HeightRequest = 1,
            Color = StoreSidebarHelper.DividerCream
        });

        var grid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(new GridLength(90)),
                new ColumnDefinition(new GridLength(2, GridUnitType.Star)),
                new ColumnDefinition(new GridLength(150)),
                new ColumnDefinition(new GridLength(130)),
                new ColumnDefinition(new GridLength(90)),
                new ColumnDefinition(new GridLength(120)),
                new ColumnDefinition(new GridLength(170)),
            },
            Padding = new Thickness(16, 12),
            ColumnSpacing = 8
        };

        // M-028 §5: the tag and the barcode are two columns; «—» is honest for an empty field.
        grid.Add(new Label
        {
            Text = row.ProductTagNumber is long tag
                ? tag.ToString(System.Globalization.CultureInfo.InvariantCulture)
                : "—",
            FontFamily = "Vazirmatn-Bold",
            FontSize = 15,
            TextColor = StoreSidebarHelper.FieldText,
            VerticalOptions = LayoutOptions.Center
        }, 0, 0);

        var nameStack = new VerticalStackLayout
        {
            Spacing = 2,
            VerticalOptions = LayoutOptions.Center
        };
        nameStack.Add(new Label
        {
            Text = row.Name,
            FontFamily = "Vazirmatn-Bold",
            FontSize = 15,
            TextColor = StoreSidebarHelper.FieldText
        });
        var subtitle = row.FormatVariantSubtitle(_groupNamesById);
        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            nameStack.Add(new Label
            {
                Text = subtitle,
                FontFamily = "Vazirmatn",
                FontSize = 12,
                TextColor = StoreSidebarHelper.SecondaryText
            });
        }

        grid.Add(nameStack, 1, 0);

        grid.Add(new Label
        {
            Text = string.IsNullOrWhiteSpace(row.Barcode) ? "—" : row.Barcode!,
            FontFamily = "Vazirmatn",
            FontSize = 14,
            TextColor = string.IsNullOrWhiteSpace(row.Barcode) ? StoreSidebarHelper.SecondaryText : StoreSidebarHelper.FieldText,
            VerticalOptions = LayoutOptions.Center
        }, 2, 0);

        grid.Add(new Label
        {
            Text = row.TablePriceDisplay,
            FontFamily = row.IsIncompletePrice ? "Vazirmatn" : "Vazirmatn-Bold",
            FontSize = 15,
            TextColor = row.IsIncompletePrice ? StoreSidebarHelper.SecondaryText : RowGreen,
            VerticalOptions = LayoutOptions.Center
        }, 3, 0);

        grid.Add(new Label
        {
            Text = row.StockDisplay,
            FontFamily = "Vazirmatn",
            FontSize = 15,
            TextColor = StoreSidebarHelper.FieldText,
            VerticalOptions = LayoutOptions.Center
        }, 4, 0);

        var badge = new Border
        {
            BackgroundColor = Color.FromArgb(row.StatusBadgeHex),
            StrokeThickness = 0,
            Padding = new Thickness(10, 4),
            HorizontalOptions = LayoutOptions.Start,
            VerticalOptions = LayoutOptions.Center,
            Content = new Label
            {
                Text = row.StatusBadgeText,
                FontFamily = "Vazirmatn-Bold",
                FontSize = 12.5,
                TextColor = Colors.White
            }
        };
        StoreSidebarHelper.ApplyRoundedCorners(badge, 6);
        grid.Add(badge, 5, 0);

        var editButton = new Button
        {
            Text = "ویرایش",
            FontFamily = "Vazirmatn-Bold",
            FontSize = 13,
            BackgroundColor = StoreSidebarHelper.WaxSurface,
            TextColor = StoreSidebarHelper.FieldText,
            CornerRadius = 8,
            MinimumHeightRequest = 38,
            Padding = new Thickness(10, 4),
            VerticalOptions = LayoutOptions.Center
        };
        SemanticProperties.SetDescription(editButton, $"ویرایش کالای {row.Name}");
        editButton.Clicked += async (_, _) =>
        {
            await Navigation.PushAsync(new ProductEditorPage(_settings, row));
        };

        // M-028 §5: delete is a soft delete behind a confirmation, never a silent removal.
        // PO-01 (screen 43): the fill was the fixed light Wax while the label «حذف» is the
        // theme-aware review colour (light orange in dark) — an unreadable word. The fill now
        // follows the theme like the label.
        var deleteButton = new Button
        {
            Text = "حذف",
            FontFamily = "Vazirmatn-Bold",
            FontSize = 13,
            BackgroundColor = StoreSidebarHelper.WaxSurface,
            TextColor = StoreSidebarHelper.StatusReview,
            CornerRadius = 8,
            MinimumHeightRequest = 38,
            Padding = new Thickness(10, 4),
            VerticalOptions = LayoutOptions.Center
        };
        SemanticProperties.SetDescription(deleteButton, $"حذف کالای {row.Name}");
        deleteButton.Clicked += async (_, _) => await ConfirmDeleteAsync(row);

        var actions = new HorizontalStackLayout
        {
            Spacing = 6,
            VerticalOptions = LayoutOptions.Center
        };
        actions.Add(editButton);
        actions.Add(deleteButton);
        grid.Add(actions, 6, 0);

        container.Add(grid);
        return container;
    }

    private HubProductEditorDataSource GroupSource => new(_httpClient, _settings!);

    private async Task LoadGroupsAsync()
    {
        try
        {
            _groups = await GroupSource.LoadGroupOptionsAsync();
            RenderGroups();
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            StorePageDiagnostics.RecordPageError(nameof(ProductsPage), exception, _settings);
            _groups = Array.Empty<GroupOption>();
            GroupsStack.Children.Clear();
            GroupsCard.IsVisible = false;
            GroupsEmptyLabel.IsVisible = true;
            GroupsEmptyLabel.Text = "دریافت گروه‌ها از سرویس کندو ناموفق بود. «بروزرسانی» را امتحان کنید.";
            GroupsStatusLabel.Text = "خطا در دریافت گروه‌ها.";
        }
    }

    private void RenderGroups()
    {
        var roots = HubProductEditorDataSource.FilterRootGroups(_groups);
        GroupsCard.IsVisible = roots.Count > 0;
        GroupsEmptyLabel.IsVisible = roots.Count == 0;
        GroupsEmptyLabel.Text = "هنوز گروهی ساخته نشده است. با «+ گروه» اولین گروه را بسازید.";

        // A selection survives a reload by id; a group that no longer exists drops it.
        if (_selectedRootId is not null &&
            roots.All(root => !string.Equals(root.GroupId, _selectedRootId, StringComparison.Ordinal)))
        {
            _selectedRootId = null;
            _selectedSubId = null;
        }

        BuildGroupManager(roots);

        GroupsSummaryLabel.Text = roots.Count > 0
            ? FormattableString.Invariant(
                $"{roots.Count} گروه و {_groups.Count - roots.Count} زیرگروه. دو سطح: گروه و زیرگروه.")
            : "دو سطح: گروه و زیرگروه. کالاهای یک گروه حذف‌شده به «بدون گروه» منتقل می‌شوند؛ کالاهای یک زیرگروه حذف‌شده در گروه خود می‌مانند.";
    }

    /// <summary>
    /// PO-10 (screen 46): the group manager is two independent dropdown fields. Clicking (or
    /// tapping) a field opens a scrollable list of every group; typing narrows it; choosing a group
    /// fills the subgroup list; with a group or subgroup chosen it can be renamed or deleted, and a
    /// subgroup can be added to the group. Built again on a data load or a theme change.
    /// PO (screens 49, 53, 54): the field pair keeps a fixed shape while the operator types — the
    /// action buttons WRAP inside the available width (they used to sit in one unbounded row that
    /// pushed the whole panel wider the moment a group was chosen), and each field has its own
    /// buttons directly under it.
    /// </summary>
    private void BuildGroupManager(IReadOnlyList<GroupOption> roots)
    {
        GroupsStack.Children.Clear();

        var groupCombo = new SearchableDropdown
        {
            Placeholder = "گروه را انتخاب کنید یا تایپ کنید",
            AccessibleName = "گروه",
            HorizontalOptions = LayoutOptions.Fill
        };
        groupCombo.SetItems(
            roots.Select(root => new DropdownItem(root.GroupId, root.LeafName)).ToList(),
            _selectedRootId);
        groupCombo.SelectionChanged += (_, item) =>
        {
            _selectedRootId = item?.Id;
            _selectedSubId = null;
            RefreshSubgroupCombo();
            RefreshGroupActions();
        };

        _subgroupCombo = new SearchableDropdown
        {
            Placeholder = "زیرگروه را انتخاب کنید یا تایپ کنید",
            AccessibleName = "زیرگروه",
            HorizontalOptions = LayoutOptions.Fill
        };
        _subgroupCombo.SelectionChanged += (_, item) =>
        {
            _selectedSubId = item?.Id;
            RefreshGroupActions();
        };

        // The group's own row keeps a reserved height, so the subgroup field below it does not jump
        // up and down each time the group choice appears or goes away while typing.
        _groupActions = new VerticalStackLayout { Spacing = 8, MinimumHeightRequest = 46 };
        _subgroupActions = new VerticalStackLayout { Spacing = 8 };

        var host = new VerticalStackLayout { Spacing = 12, Padding = new Thickness(16) };
        host.Add(LabeledRow("گروه", groupCombo));
        host.Add(_groupActions);
        host.Add(LabeledRow("زیرگروه", _subgroupCombo));
        host.Add(_subgroupActions);
        GroupsStack.Add(host);

        RefreshSubgroupCombo();
        RefreshGroupActions();
    }

    private static View LabeledRow(string label, View field)
    {
        var grid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(new GridLength(90)),
                new ColumnDefinition(GridLength.Star)
            },
            ColumnSpacing = 10
        };
        grid.Add(new Label
        {
            Text = label,
            FontFamily = "Vazirmatn-Bold",
            FontSize = 15,
            TextColor = StoreSidebarHelper.FieldText,
            VerticalOptions = LayoutOptions.Start,
            Margin = new Thickness(0, 12, 0, 0)
        }, 0, 0);
        grid.Add(field, 1, 0);
        return grid;
    }

    /// <summary>Buttons laid out in a row that wraps instead of growing wider than the panel.</summary>
    private static FlexLayout ButtonWrap() => new()
    {
        Direction = Microsoft.Maui.Layouts.FlexDirection.Row,
        Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap,
        JustifyContent = Microsoft.Maui.Layouts.FlexJustify.Start,
        AlignItems = Microsoft.Maui.Layouts.FlexAlignItems.Start,
        Margin = new Thickness(100, 0, 0, 0)
    };

    private void RefreshSubgroupCombo()
    {
        if (_subgroupCombo is null)
        {
            return;
        }

        if (_selectedRootId is null)
        {
            _subgroupCombo.SetItems(Array.Empty<DropdownItem>(), null);
            _subgroupCombo.IsEnabled = false;
            return;
        }

        var subgroups = HubProductEditorDataSource.FilterSubGroups(_groups, _selectedRootId);
        _subgroupCombo.SetItems(
            subgroups.Select(sub => new DropdownItem(sub.GroupId, sub.LeafName)).ToList(),
            _selectedSubId);
        _subgroupCombo.IsEnabled = true;
    }

    private void RefreshGroupActions()
    {
        if (_groupActions is null || _subgroupActions is null)
        {
            return;
        }

        _groupActions.Children.Clear();
        _subgroupActions.Children.Clear();
        var root = _selectedRootId is null
            ? null
            : _groups.FirstOrDefault(group => string.Equals(group.GroupId, _selectedRootId, StringComparison.Ordinal));
        if (root is null)
        {
            _groupActions.Add(new Label
            {
                Text = "برای تغییر نام، افزودن زیرگروه یا حذف، اول یک گروه را انتخاب کنید.",
                FontFamily = "Vazirmatn",
                FontSize = 13,
                Margin = new Thickness(100, 0, 0, 0),
                TextColor = StoreSidebarHelper.SecondaryText
            });
            return;
        }

        var subgroups = HubProductEditorDataSource.FilterSubGroups(_groups, root.GroupId);
        var rootProducts = root.ProductCount + subgroups.Sum(child => child.ProductCount);

        var groupRow = ButtonWrap();
        groupRow.Add(SmallButton("تغییر نام گروه", () => BeginGroupRename(root)));
        groupRow.Add(SmallButton("+ زیرگروه", () => BeginAddSubgroup(root)));
        groupRow.Add(SmallButton("حذف گروه", () => _ = ConfirmDeleteGroupAsync(root, rootProducts, isSubgroup: false), danger: true));
        _groupActions.Add(groupRow);

        var sub = _selectedSubId is null
            ? null
            : subgroups.FirstOrDefault(child => string.Equals(child.GroupId, _selectedSubId, StringComparison.Ordinal));
        if (sub is not null)
        {
            var subRow = ButtonWrap();
            subRow.Add(SmallButton("تغییر نام زیرگروه", () => BeginGroupRename(sub)));
            subRow.Add(SmallButton("حذف زیرگروه", () => _ = ConfirmDeleteGroupAsync(sub, sub.ProductCount, isSubgroup: true), danger: true));
            _subgroupActions.Add(subRow);
        }
    }

    private static Button SmallButton(string text, Action onClick, bool danger = false)
    {
        // PO-01: theme-aware fill AND label (the fixed light Wax fill made these unreadable in the
        // dark theme); rebuilt on a theme change by OnThemeChanged.
        var button = new Button
        {
            Text = text,
            FontFamily = "Vazirmatn-Bold",
            FontSize = 13,
            BackgroundColor = StoreSidebarHelper.WaxSurface,
            TextColor = danger ? StoreSidebarHelper.StatusReview : StoreSidebarHelper.FieldText,
            CornerRadius = 8,
            MinimumHeightRequest = 38,
            Padding = new Thickness(10, 4),
            Margin = new Thickness(0, 0, 6, 6),
            VerticalOptions = LayoutOptions.Center
        };
        button.Clicked += (_, _) => onClick();
        return button;
    }

    private void BeginGroupRename(GroupOption group)
    {
        CloseCreateGroupRow();
        _groupEditorMode = GroupEditorMode.Rename;
        _groupEditorGroupId = group.GroupId;
        _groupEditorOriginalText = group.LeafName;
        GroupEditorTitleLabel.Text = $"تغییر نام «{group.LeafName}»";
        GroupEditorNameEntry.Text = group.LeafName;
        GroupEditorCard.IsVisible = true;
        GroupEditorNameEntry.Focus();
    }

    private void BeginAddSubgroup(GroupOption root)
    {
        CloseCreateGroupRow();
        _groupEditorMode = GroupEditorMode.AddSubgroup;
        _groupEditorGroupId = root.GroupId;
        _groupEditorOriginalText = string.Empty;
        GroupEditorTitleLabel.Text = $"زیرگروه تازه در «{root.LeafName}»";
        GroupEditorNameEntry.Text = string.Empty;
        GroupEditorCard.IsVisible = true;
        GroupEditorNameEntry.Focus();
    }

    private void CloseGroupEditor()
    {
        _groupEditorMode = GroupEditorMode.None;
        _groupEditorGroupId = null;
        _groupEditorOriginalText = string.Empty;
        GroupEditorCard.IsVisible = false;
        GroupEditorNameEntry.Text = string.Empty;
    }

    private void OnGroupEditorCancelClicked(object? sender, EventArgs e) => CloseGroupEditor();

    private async void OnGroupEditorSaveClicked(object? sender, EventArgs e)
    {
        var name = GroupEditorNameEntry.Text?.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            GroupsStatusLabel.Text = "نام گروه نمی‌تواند خالی باشد.";
            return;
        }

        if (!HasValidSettings(_settings) || _groupEditorGroupId is null)
        {
            GroupsStatusLabel.Text = "تنظیمات اتصال به سرویس کندو و نشست دستگاه لازم است.";
            return;
        }

        GroupEditorSaveButton.IsEnabled = false;
        try
        {
            if (_groupEditorMode == GroupEditorMode.Rename)
            {
                await GroupSource.RenameGroupAsync(_groupEditorGroupId, name);
                GroupsStatusLabel.Text = $"نام گروه به «{name}» تغییر کرد.";
            }
            else if (_groupEditorMode == GroupEditorMode.AddSubgroup)
            {
                var parent = _groups.FirstOrDefault(group =>
                    string.Equals(group.GroupId, _groupEditorGroupId, StringComparison.Ordinal));
                await GroupSource.CreateGroupAsync(name, _groupEditorGroupId, parent?.LeafName);
                GroupsStatusLabel.Text = $"زیرگروه «{name}» ساخته شد.";
            }

            CloseGroupEditor();
            await LoadGroupsAsync();
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            StorePageDiagnostics.RecordPageError(nameof(ProductsPage), exception, _settings);
            GroupsStatusLabel.Text = DescribeGroupFailure(exception);
        }
        finally
        {
            GroupEditorSaveButton.IsEnabled = true;
        }
    }

    private async void OnCreateGroupClicked(object? sender, EventArgs e)
    {
        var name = CreateGroupNameEntry.Text?.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            GroupsStatusLabel.Text = "نام گروه نمی‌تواند خالی باشد.";
            return;
        }

        if (!HasValidSettings(_settings))
        {
            GroupsStatusLabel.Text = "تنظیمات اتصال به سرویس کندو و نشست دستگاه لازم است.";
            return;
        }

        CreateGroupButton.IsEnabled = false;
        try
        {
            await GroupSource.CreateGroupAsync(name);
            CloseCreateGroupRow();
            GroupsStatusLabel.Text = $"گروه «{name}» ساخته شد.";
            await LoadGroupsAsync();
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            StorePageDiagnostics.RecordPageError(nameof(ProductsPage), exception, _settings);
            GroupsStatusLabel.Text = DescribeGroupFailure(exception);
        }
        finally
        {
            CreateGroupButton.IsEnabled = true;
        }
    }

    private async Task ConfirmDeleteGroupAsync(GroupOption group, int affectedProducts, bool isSubgroup)
    {
        if (!HasValidSettings(_settings))
        {
            GroupsStatusLabel.Text = "تنظیمات اتصال به سرویس کندو و نشست دستگاه لازم است.";
            return;
        }

        var countText = FormattableString.Invariant($"{affectedProducts} کالا");
        var message = isSubgroup
            ? $"زیرگروه «{group.LeafName}» حذف می‌شود. {countText} در گروه بالای آن باقی می‌ماند. حذف ادامه یابد؟"
            : $"گروه «{group.LeafName}» و زیرگروه‌هایش حذف می‌شوند. {countText} به «بدون گروه» منتقل می‌شود. حذف ادامه یابد؟";

        var confirmed = await KandooDialog.ShowAsync(this, "حذف گروه", message, "حذف", "انصراف");
        if (!confirmed)
        {
            return;
        }

        try
        {
            var outcome = await GroupSource.DeleteGroupAsync(group.GroupId);
            GroupsStatusLabel.Text = FormattableString.Invariant(
                $"«{group.LeafName}» حذف شد؛ {outcome.AffectedProducts} کالا جابه‌جا شد.");
            await LoadGroupsAsync();
            // The list carries the group names, and a deleted group changed them.
            await LoadFromHubAsync();
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            StorePageDiagnostics.RecordPageError(nameof(ProductsPage), exception, _settings);
            GroupsStatusLabel.Text = DescribeGroupFailure(exception);
        }
    }

    /// <summary>
    /// The Hub's own words decide the message: a duplicate at the same level, a missing level
    /// permission, or a network problem each read differently and none of them guess.
    /// </summary>
    private static string DescribeGroupFailure(Exception exception)
    {
        var text = exception.Message;
        if (text.Contains("DUPLICATE_GROUP_NAME", StringComparison.Ordinal))
        {
            return "گروهی با همین نام در این سطح وجود دارد. نام دیگری انتخاب کنید.";
        }

        if (text.Contains("INSUFFICIENT_LEVEL", StringComparison.Ordinal))
        {
            return "سطح دسترسی این دستگاه اجازهٔ مدیریت گروه‌ها را ندارد؛ با مدیر فروشگاه تماس بگیرید.";
        }

        if (exception is HttpRequestException or TaskCanceledException)
        {
            return HubServiceMessages.UnavailableTitle;
        }

        return "مدیریت گروه‌ها ناموفق بود.";
    }

    /// <summary>
    /// M-028 §5: the row leaves the list and stops being offered on new invoices, while old
    /// invoices and stock events stay intact — so the confirmation says exactly that.
    /// </summary>
    private async Task ConfirmDeleteAsync(ProductRow row)
    {
        if (!HasValidSettings(_settings))
        {
            StatusLabel.Text = "تنظیمات اتصال به سرویس کندو و نشست دستگاه لازم است.";
            return;
        }

        var confirmed = await KandooDialog.ShowAsync(
            this,
            "حذف کالا",
            $"کالای «{row.Name}» از فهرست کالاها و از فاکتورهای جدید حذف می‌شود؛ فاکتورهای قبلی و رویدادهای موجودی آن دست‌نخورده می‌مانند. حذف ادامه یابد؟",
            "حذف کالا",
            "انصراف");
        if (!confirmed)
        {
            return;
        }

        try
        {
            var source = new HubProductEditorDataSource(_httpClient, _settings!);
            await source.RetireProductAsync(row.ProductId, row.Version);
            _allRows = _allRows.Where(candidate =>
                !string.Equals(candidate.ProductId, row.ProductId, StringComparison.Ordinal)).ToArray();
            RenderFilteredRows();
            StatusLabel.Text = $"کالای «{row.Name}» حذف شد (حذف نرم؛ تاریخچه‌اش باقی است).";
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _lastError = StorePageDiagnostics.RecordPageError(nameof(ProductsPage), exception, _settings);
            StatusLabel.Text = "حذف کالا ناموفق بود.";
        }
    }

    private async void OnCopyReportClicked(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_lastError))
            return;

        try
        {
            await Clipboard.Default.SetTextAsync(_lastError);
            CopyReportButton.Text = "گزارش کپی شد";
        }
        catch (Exception)
        {
            CopyReportButton.Text = HubServiceMessages.CopyReportFailed;
        }
    }

    private void UpdateEmptyState(bool isEmpty, string? errorMessage, bool isHubOffline = false)
    {
        EmptyState.IsVisible = isEmpty;
        TableCard.IsVisible = !isEmpty;
        var hasError = !string.IsNullOrWhiteSpace(errorMessage);
        EmptyState.Stroke = hasError
            ? StoreSidebarHelper.Review
            : (KandooTheme.Current() == AppTheme.Dark
                ? Color.FromArgb("#3D3225")
                : StoreSidebarHelper.DividerCream);
        EmptyState.StrokeThickness = hasError ? 2 : 1;
        RetryLoadButton.IsVisible = hasError;
        CopyReportButton.IsVisible = hasError;
        CopyReportButton.Text = "کپی گزارش خطا";
        EmptyStateTitleLabel.Text = hasError
            ? (isHubOffline ? HubServiceMessages.UnavailableTitle : HubServiceMessages.UnexpectedTitle)
            : "هیچ کالایی یافت نشد";
        // PO defect (empty state unreadable in light theme): the title color is owned by the
        // XAML AppThemeBinding (Light=Ink / Dark=DarkText) on EmptyStateTitleLabel. Setting it
        // imperatively here went STALE after a runtime Moon/Sun toggle (the binding updates on
        // theme change, an imperative assignment does not), which painted the dark-theme cream
        // #F4EBDD on the light white card (1.18:1). The error accent stays with the Review
        // stroke below plus the Review/DarkReview EmptyStateErrorLabel.
        EmptyStateSubtitleLabel.Text = hasError
            ? (isHubOffline
                ? HubServiceMessages.UnavailableSubtitle
                : HubServiceMessages.UnexpectedSubtitle)
            : "کالایی مطابق جست‌وجو یا فیلتر انتخابی وجود ندارد. با دکمهٔ «کالای جدید» اولین کالا را ثبت کنید.";
        // M-025 item 4: no exception text (and no port number) on screen.
        EmptyStateErrorLabel.Text = string.Empty;
        EmptyStateErrorLabel.IsVisible = false;
    }

    // M-026 §2 precedent: rows built at runtime must follow the theme. Main's #128 delivered the
    // shared accessors (StoreSidebarHelper.FieldText / SecondaryText), so this lane's local
    // RowInk/RowMuted pair is gone — one token source per surface.

    // Green #256B43 on White = 6.44:1; DarkGreen #6FD096 on DarkCard #2A221C is the token pair the
    // design system already measured (>= 6.6:1) for body green text.
    private static Color RowGreen =>
        KandooTheme.Current() == AppTheme.Dark ? Color.FromArgb("#6FD096") : StoreSidebarHelper.Green;

    private static bool HasValidSettings(HubConnectionSettings? settings) =>
        settings is not null &&
        !string.IsNullOrWhiteSpace(settings.BaseUrl) &&
        settings.StoreId != Guid.Empty &&
        !string.IsNullOrWhiteSpace(settings.SessionToken);

    private static bool IsExpected(Exception exception) => exception is ArgumentException or
        FormatException or HttpRequestException or JsonException or InvalidOperationException or
        TaskCanceledException or CryptographicException;
}
