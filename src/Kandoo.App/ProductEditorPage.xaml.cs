using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Kandoo.Core;

using Kandoo.App.Logic;

namespace Kandoo.App;

public partial class ProductEditorPage : ContentPage
{
    private const int MaxCustomFieldCount = 32;
    private readonly HttpClient _httpClient = StoreSidebarHelper.CreateHubHttpClient();
    private readonly List<CustomFieldRowBinding> _customFieldRows = new();
    private readonly List<CustomFieldRowBinding> _editCustomFieldRows = new();
    private HubConnectionSettings? _settings;
    private IReadOnlyList<GroupOption> _groupOptions = Array.Empty<GroupOption>();
    private IReadOnlyList<GroupOption> _rootGroups = Array.Empty<GroupOption>();
    private IReadOnlyList<GroupOption> _createSubGroups = Array.Empty<GroupOption>();
    private IReadOnlyList<GroupOption> _editSubGroups = Array.Empty<GroupOption>();
    private IReadOnlyList<ProductOperatorField> _currentOperatorFields = Array.Empty<ProductOperatorField>();
    private string? _currentSpecification;
    private bool _stockUnconfirmed;
    private ProductRow? _editingProduct;
    private long _currentVersion = 1;
    private long _currentStockMillis;
    private string? _lastError;

    public ProductEditorPage(HubConnectionSettings? settings = null)
        : this(settings, existingProduct: null)
    {
    }

    public ProductEditorPage(HubConnectionSettings? settings, ProductRow? existingProduct)
    {
        _settings = HubConnectionResolver.Resolve(settings) ?? settings;
        _editingProduct = existingProduct;

        InitializeComponent();
        StoreSidebarHelper.AttachSidebar(
            this,
            SidebarHost,
            StoreSidebarSection.Products,
            () => _settings);

        ApplyRoundedChrome();
        WireKeyboardFocusChain();

        if (_editingProduct is null)
        {
            ConfigureCreateMode();
        }
        else
        {
            ConfigureEditMode(_editingProduct);
        }
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        if (HasValidSettings(_settings) && _groupOptions.Count == 0)
        {
            await TryLoadGroupsAsync();
        }
    }

    private void ConfigureCreateMode()
    {
        Title = "ثبت کالای جدید";
        PageTitleLabel.Text = "ثبت کالای جدید";
        CreateModeSection.IsVisible = true;
        EditModeSection.IsVisible = false;

        // Seed one custom operator field row right after نام کالا matching Row 2 of Product.dc.html.
        InsertCustomFieldRowAfter(CreateNameRow, initialKey: string.Empty, initialValue: string.Empty);
    }

    private void ConfigureEditMode(ProductRow product)
    {
        Title = "ویرایش کالا";
        PageTitleLabel.Text = "ویرایش کالا";
        CreateModeSection.IsVisible = false;
        EditModeSection.IsVisible = true;

        _currentVersion = Math.Max(1, product.Version);
        _currentStockMillis = product.StockMillis ?? 0;
        _currentOperatorFields = product.OperatorFields ?? Array.Empty<ProductOperatorField>();
        _currentSpecification = product.Specification;
        _stockUnconfirmed = product.StockUnconfirmed ||
                            HubProductEditorDataSource.HasUnconfirmedStockMarker(_currentOperatorFields) ||
                            HubProductEditorDataSource.HasUnconfirmedStockSpecificationMarker(_currentSpecification);

        EditNameEntry.Text = product.Name;
        EditPriceEntry.Text = product.UnitPriceRials.ToString(CultureInfo.InvariantCulture);
        EditPurchasePriceEntry.Text = product.PurchasePriceRials?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
        EditTagEntry.Text = product.ProductTagNumber?.ToString(CultureInfo.InvariantCulture) ?? product.CodeDisplay;
        EditTypeEntry.Text = product.Type ?? string.Empty;
        EditColorEntry.Text = product.Color ?? string.Empty;

        _editCustomFieldRows.Clear();
        EditCustomFieldsStack.Children.Clear();
        foreach (var field in HubProductEditorDataSource.FilterEditableOperatorFields(_currentOperatorFields))
        {
            InsertEditCustomFieldRow(field.Key, field.Value);
        }

        UpdateCurrentStockLabel();
    }

    private void ApplyRoundedChrome()
    {
        StoreSidebarHelper.ApplyRoundedCorners(HintCardBorder, 16);
        StoreSidebarHelper.ApplyRoundedCorners(CreateFormCardBorder, 16);
        StoreSidebarHelper.ApplyRoundedCorners(EditDetailsCardBorder, 16);
        StoreSidebarHelper.ApplyRoundedCorners(EditStockCardBorder, 16);

        Border[] inputBorders =
        {
            CreateNameBorder, CreateTypeBorder, CreateColorBorder, CreatePriceBorder,
            CreatePurchasePriceBorder, CreateTagBorder, CreateStockBorder, CreateLegacyCodeBorder,
            CreateGroupBorder, CreateSubGroupBorder,
            EditNameBorder, EditPriceBorder, EditPurchasePriceBorder, EditTagBorder,
            EditTypeBorder, EditColorBorder, EditGroupBorder, EditSubGroupBorder,
            StockDeltaBorder, StockReasonBorder
        };
        foreach (var border in inputBorders)
        {
            StoreSidebarHelper.ApplyRoundedCorners(border, 8);
        }
    }

    private void WireKeyboardFocusChain()
    {
        CreateNameEntry.Completed += (_, _) => FocusNextVisibleEntry(CreateTypeRow, CreateTypeEntry, CreateColorRow, CreateColorEntry, CreatePriceRow, CreatePriceEntry);
        CreateTypeEntry.Completed += (_, _) => FocusNextVisibleEntry(CreateColorRow, CreateColorEntry, CreatePriceRow, CreatePriceEntry, CreateStockRow, CreateStockEntry);
        CreateColorEntry.Completed += (_, _) => FocusNextVisibleEntry(CreatePriceRow, CreatePriceEntry, CreateStockRow, CreateStockEntry, CreateStockRow, CreateStockEntry);
        CreatePriceEntry.Completed += (_, _) => FocusNextVisibleEntry(CreatePurchasePriceRow, CreatePurchasePriceEntry, CreateTagRow, CreateTagEntry, CreateStockRow, CreateStockEntry);
        CreatePurchasePriceEntry.Completed += (_, _) => FocusNextVisibleEntry(CreateTagRow, CreateTagEntry, CreateStockRow, CreateStockEntry, CreateStockRow, CreateStockEntry);
        CreateTagEntry.Completed += (_, _) => CreateStockEntry.Focus();
        CreateStockEntry.Completed += (_, _) =>
        {
            if (CreateLegacyCodeRow.IsVisible)
            {
                CreateLegacyCodeEntry.Focus();
            }
        };
    }

    private static void FocusNextVisibleEntry(
        VisualElement firstRow, Entry firstEntry,
        VisualElement secondRow, Entry secondEntry,
        VisualElement fallbackRow, Entry fallbackEntry)
    {
        if (firstRow.IsVisible)
        {
            firstEntry.Focus();
        }
        else if (secondRow.IsVisible)
        {
            secondEntry.Focus();
        }
        else if (fallbackRow.IsVisible)
        {
            fallbackEntry.Focus();
        }
    }

    private async Task TryLoadGroupsAsync()
    {
        try
        {
            var source = new HubProductEditorDataSource(_httpClient, _settings!);
            _groupOptions = await source.LoadGroupOptionsAsync();
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _groupOptions = Array.Empty<GroupOption>();
        }

        _rootGroups = HubProductEditorDataSource.FilterRootGroups(_groupOptions);
        PopulateCascadePickers(
            CreateGroupPicker,
            CreateSubGroupPicker,
            selectedGroupKey: null,
            isEdit: false);
        PopulateCascadePickers(
            EditGroupPicker,
            EditSubGroupPicker,
            selectedGroupKey: _editingProduct?.GroupId,
            isEdit: true);
    }

    private void PopulateCascadePickers(
        Picker rootPicker,
        Picker subPicker,
        string? selectedGroupKey,
        bool isEdit)
    {
        var (rootId, subId) = HubProductEditorDataSource.ResolveCascadeSelection(_groupOptions, selectedGroupKey);

        rootPicker.Items.Clear();
        rootPicker.Items.Add("بدون گروه");
        var rootSelectedIdx = 0;
        for (var i = 0; i < _rootGroups.Count; i++)
        {
            rootPicker.Items.Add(_rootGroups[i].LeafName);
            if (rootId is not null && string.Equals(_rootGroups[i].GroupId, rootId, StringComparison.Ordinal))
            {
                rootSelectedIdx = i + 1;
            }
        }

        rootPicker.SelectedIndex = rootSelectedIdx;
        RefreshSubGroupPicker(rootId, subPicker, subId, isEdit);
    }

    private void RefreshSubGroupPicker(
        string? selectedRootGroupId,
        Picker subPicker,
        string? selectedSubGroupId,
        bool isEdit)
    {
        var subGroups = HubProductEditorDataSource.FilterSubGroups(_groupOptions, selectedRootGroupId);
        if (isEdit)
        {
            _editSubGroups = subGroups;
        }
        else
        {
            _createSubGroups = subGroups;
        }

        subPicker.Items.Clear();
        // M-026 §1: the FORM reads "بدون زیرگروه"; "همه" belongs to the list filter only.
        subPicker.Items.Add("بدون زیرگروه");
        var subIdx = 0;
        for (var i = 0; i < subGroups.Count; i++)
        {
            subPicker.Items.Add(subGroups[i].LeafName);
            if (selectedSubGroupId is not null &&
                string.Equals(subGroups[i].GroupId, selectedSubGroupId, StringComparison.Ordinal))
            {
                subIdx = i + 1;
            }
        }

        subPicker.SelectedIndex = subIdx;
        // M-026 §1: the subgroup picker is disabled until a GROUP is selected, with a hint saying so —
        // not merely "no subgroups exist", which is a different state with a different fix (create one).
        var hasGroup = !string.IsNullOrWhiteSpace(selectedRootGroupId);
        subPicker.IsEnabled = hasGroup && subGroups.Count > 0;
        UpdateSubGroupAffordances(hasGroup);

        // A newly created/selected group must never leave a stale subgroup behind it.
        if (!hasGroup)
        {
            subPicker.SelectedIndex = 0;
        }
    }

    /// <summary>
    /// Keeps the two M-026 §1 affordances honest: «+ زیرگروه» exists only while a group is selected, and
    /// the hint appears exactly when it is disabled (so a dimmed control always explains itself).
    /// </summary>
    private void UpdateSubGroupAffordances(bool hasGroup)
    {
        CreateNewSubGroupButton.IsEnabled = hasGroup;
        CreateGroupHintLabel.IsVisible = !hasGroup;
    }

    private void OnCreateGroupChanged(object? sender, EventArgs e)
    {
        var rootId = GetSelectedRootGroupId(CreateGroupPicker);
        RefreshSubGroupPicker(rootId, CreateSubGroupPicker, selectedSubGroupId: null, isEdit: false);
    }

    private async void OnCreateNewGroupClicked(object? sender, EventArgs e)
    {
        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        if (!HasValidSettings(_settings))
        {
            // M-025 item 4 / M-026 §3: the store user never reads the word "هاب".
            ShowStatus("برای تعریف گروه، اتصال به سرویس کندو لازم است.", isError: true);
            return;
        }

        var parentId = GetSelectedRootGroupId(CreateGroupPicker);
        var parentName = parentId is not null
            ? _rootGroups.FirstOrDefault(g => string.Equals(g.GroupId, parentId, StringComparison.Ordinal))?.LeafName
            : null;
        var promptTitle = parentId is null ? "تعریف گروه اصلی جدید" : $"تعریف زیرگروه در «{parentName}»";
        var entered = await DisplayPromptAsync(promptTitle, "نام گروه یا زیرگروه را وارد کنید:", "ثبت", "انصراف");
        if (string.IsNullOrWhiteSpace(entered))
        {
            return;
        }

        try
        {
            var source = new HubProductEditorDataSource(_httpClient, _settings!);
            var created = await source.CreateGroupAsync(entered.Trim(), parentId, parentName);
            await TryLoadGroupsAsync();
            PopulateCascadePickers(CreateGroupPicker, CreateSubGroupPicker, created.GroupId, isEdit: false);
            ShowStatus($"گروه «{created.Name}» ثبت و انتخاب شد.", isError: false);
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _lastError = StorePageDiagnostics.RecordPageError(nameof(ProductEditorPage), exception, _settings);
            var (text, allowCopy) = ProductGroupErrorWording.Explain(exception.Message);
            ShowStatus(text, isError: true, allowCopyError: allowCopy);
        }
    }

    /// <summary>
    /// M-026 §1: «+ زیرگروه» creates a subgroup under the group that is selected and then selects the new
    /// subgroup. It never creates a top-level group — that is what «+ گروه» is for, whatever is selected.
    /// </summary>
    private async void OnCreateNewSubGroupClicked(object? sender, EventArgs e)
    {
        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        if (!HasValidSettings(_settings))
        {
            ShowStatus("برای تعریف گروه یا زیرگروه جدید، اتصال فعال به هاب لازم است.", isError: true);
            return;
        }

        var parentId = GetSelectedRootGroupId(CreateGroupPicker);
        if (parentId is null)
        {
            // Should be unreachable: the button is disabled without a group. Re-stated because a
            // disabled control that still fires (UIA, accessibility action) must not create an orphan.
            ShowStatus("اول گروه را انتخاب کنید.", isError: true);
            return;
        }

        var parentName = _rootGroups.FirstOrDefault(g => string.Equals(g.GroupId, parentId, StringComparison.Ordinal))?.LeafName;
        var entered = await DisplayPromptAsync($"تعریف زیرگروه در «{parentName}»", "نام زیرگروه را وارد کنید:", "ثبت", "انصراف");
        if (string.IsNullOrWhiteSpace(entered))
        {
            return;
        }

        try
        {
            var source = new HubProductEditorDataSource(_httpClient, _settings!);
            var created = await source.CreateGroupAsync(entered.Trim(), parentId, parentName);
            await TryLoadGroupsAsync();
            PopulateCascadePickers(CreateGroupPicker, CreateSubGroupPicker, created.GroupId, isEdit: false);
            ShowStatus($"زیرگروه «{created.Name}» ثبت و انتخاب شد.", isError: false);
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _lastError = StorePageDiagnostics.RecordPageError(nameof(ProductEditorPage), exception, _settings);
            // M-026 §1 + M-025 item 4: a same-level duplicate is a normal user mistake and reads as a
            // sentence; a technical failure is short Persian with the details behind copy-report.
            var (text, allowCopy) = ProductGroupErrorWording.Explain(exception.Message);
            ShowStatus(text, isError: true, allowCopyError: allowCopy);
        }
    }

    private void OnEditGroupChanged(object? sender, EventArgs e)
    {
        var rootId = GetSelectedRootGroupId(EditGroupPicker);
        RefreshSubGroupPicker(rootId, EditSubGroupPicker, selectedSubGroupId: null, isEdit: true);
    }

    private string? GetSelectedRootGroupId(Picker rootPicker)
    {
        var idx = rootPicker.SelectedIndex;
        return idx > 0 && idx <= _rootGroups.Count
            ? _rootGroups[idx - 1].GroupId
            : null;
    }

    private string? GetEffectiveSelectedGroupId(Picker rootPicker, Picker subPicker, bool isEdit)
    {
        var rootId = GetSelectedRootGroupId(rootPicker);
        if (rootId is null)
        {
            return null;
        }

        var subs = isEdit ? _editSubGroups : _createSubGroups;
        var subIdx = subPicker.SelectedIndex;
        if (subIdx > 0 && subIdx <= subs.Count)
        {
            return subs[subIdx - 1].GroupId;
        }

        return rootId;
    }

    private void OnAddCustomFieldClicked(object? sender, EventArgs e)
    {
        if (_customFieldRows.Count >= MaxCustomFieldCount)
        {
            ShowStatus($"حداکثر {MaxCustomFieldCount} فیلد سفارشی قابل افزودن است.", isError: true);
            return;
        }

        var anchorGrid = (sender as Element)?.Parent as Grid;
        InsertCustomFieldRowAfter(anchorGrid, string.Empty, string.Empty);
    }

    private void InsertCustomFieldRowAfter(Grid? anchorRow, string initialKey, string initialValue)
    {
        var rowGrid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(new GridLength(130)),
                new ColumnDefinition(new GridLength(1, GridUnitType.Star)),
                new ColumnDefinition(new GridLength(44)),
                new ColumnDefinition(new GridLength(44)),
                new ColumnDefinition(new GridLength(140)),
            },
            ColumnSpacing = 10
        };

        // M-027 §1 defect (evidence b8d7175): these rows were hard-coded white with near-black text, so
        // on a dark page they were the PO's "white custom-field box" and their placeholder measured
        // 1.75:1. The rows are built in code, so they cannot use AppThemeBinding like the markup rows;
        // they ask the theme instead. Both the create and the edit builder use the same helpers.
        var keyEntry = new Entry
        {
            Text = initialKey,
            Placeholder = "[نام فیلد شما]",
            BackgroundColor = StoreSidebarHelper.FieldBackground(),
            TextColor = StoreSidebarHelper.FieldText(),
            PlaceholderColor = StoreSidebarHelper.FieldPlaceholder(),
            FontFamily = "Vazirmatn-Bold",
            FontSize = 14,
            MinimumHeightRequest = 44
        };
        var keyBorder = new Border
        {
            BackgroundColor = StoreSidebarHelper.FieldBackground(),
            Stroke = StoreSidebarHelper.FieldStroke(),
            StrokeThickness = 1,
            Padding = new Thickness(6, 0),
            Content = keyEntry
        };
        StoreSidebarHelper.ApplyRoundedCorners(keyBorder, 8);

        var valueEntry = new Entry
        {
            Text = initialValue,
            Placeholder = "[مقدار]",
            BackgroundColor = StoreSidebarHelper.FieldBackground(),
            TextColor = StoreSidebarHelper.FieldText(),
            PlaceholderColor = StoreSidebarHelper.FieldPlaceholder(),
            FontFamily = "Vazirmatn",
            FontSize = 16,
            MinimumHeightRequest = 44
        };
        var valueBorder = new Border
        {
            BackgroundColor = StoreSidebarHelper.FieldBackground(),
            Stroke = StoreSidebarHelper.FieldStroke(),
            StrokeThickness = 1,
            Padding = new Thickness(8, 0),
            Content = valueEntry
        };
        StoreSidebarHelper.ApplyRoundedCorners(valueBorder, 8);

        var plusButton = new Button
        {
            Text = "+",
            FontFamily = "Vazirmatn-Bold",
            FontSize = 18,
            BackgroundColor = StoreSidebarHelper.Wax,
            TextColor = StoreSidebarHelper.Ink,
            CornerRadius = 8,
            MinimumWidthRequest = 44,
            MinimumHeightRequest = 44,
            Padding = 0
        };
        plusButton.Clicked += OnAddCustomFieldClicked;

        var minusButton = new Button
        {
            Text = "−",
            FontFamily = "Vazirmatn-Bold",
            FontSize = 18,
            BackgroundColor = StoreSidebarHelper.Wax,
            TextColor = StoreSidebarHelper.Ink,
            CornerRadius = 8,
            MinimumWidthRequest = 44,
            MinimumHeightRequest = 44,
            Padding = 0
        };

        var tagLabel = new Label
        {
            Text = "فیلد اضافه‌شده توسط شما",
            FontFamily = "Vazirmatn",
            FontSize = 13,
            TextColor = StoreSidebarHelper.FieldPlaceholder(),
            VerticalOptions = LayoutOptions.Center
        };

        rowGrid.Add(keyBorder, 0, 0);
        rowGrid.Add(valueBorder, 1, 0);
        rowGrid.Add(plusButton, 2, 0);
        rowGrid.Add(minusButton, 3, 0);
        rowGrid.Add(tagLabel, 4, 0);

        var binding = new CustomFieldRowBinding(rowGrid, keyEntry, valueEntry);
        minusButton.Clicked += (_, _) =>
        {
            _customFieldRows.Remove(binding);
            CreateRowsStack.Children.Remove(rowGrid);
        };

        var anchorIndex = anchorRow is not null ? CreateRowsStack.Children.IndexOf(anchorRow) : -1;
        if (anchorIndex >= 0 && anchorIndex + 1 <= CreateRowsStack.Children.Count)
        {
            CreateRowsStack.Insert(anchorIndex + 1, rowGrid);
        }
        else
        {
            CreateRowsStack.Add(rowGrid);
        }

        _customFieldRows.Add(binding);
    }

    private void OnAddEditCustomFieldClicked(object? sender, EventArgs e)
    {
        if (_editCustomFieldRows.Count >= MaxCustomFieldCount)
        {
            ShowStatus($"حداکثر {MaxCustomFieldCount} فیلد سفارشی قابل افزودن است.", isError: true);
            return;
        }

        InsertEditCustomFieldRow(string.Empty, string.Empty);
    }

    private void InsertEditCustomFieldRow(string initialKey, string initialValue)
    {
        var rowGrid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(new GridLength(170)),
                new ColumnDefinition(new GridLength(1, GridUnitType.Star)),
                new ColumnDefinition(new GridLength(44))
            },
            ColumnSpacing = 10
        };

        var keyEntry = new Entry
        {
            Text = initialKey,
            Placeholder = "[نام فیلد شما]",
            BackgroundColor = StoreSidebarHelper.FieldBackground(),
            TextColor = StoreSidebarHelper.FieldText(),
            PlaceholderColor = StoreSidebarHelper.FieldPlaceholder(),
            FontFamily = "Vazirmatn-Bold",
            FontSize = 14,
            MinimumHeightRequest = 42
        };
        var keyBorder = new Border
        {
            BackgroundColor = StoreSidebarHelper.FieldBackground(),
            Stroke = StoreSidebarHelper.FieldStroke(),
            StrokeThickness = 1,
            Padding = new Thickness(6, 0),
            Content = keyEntry
        };
        StoreSidebarHelper.ApplyRoundedCorners(keyBorder, 8);

        var valueEntry = new Entry
        {
            Text = initialValue,
            Placeholder = "[مقدار]",
            BackgroundColor = StoreSidebarHelper.FieldBackground(),
            TextColor = StoreSidebarHelper.FieldText(),
            PlaceholderColor = StoreSidebarHelper.FieldPlaceholder(),
            FontFamily = "Vazirmatn",
            FontSize = 15,
            MinimumHeightRequest = 42
        };
        var valueBorder = new Border
        {
            BackgroundColor = StoreSidebarHelper.FieldBackground(),
            Stroke = StoreSidebarHelper.FieldStroke(),
            StrokeThickness = 1,
            Padding = new Thickness(8, 0),
            Content = valueEntry
        };
        StoreSidebarHelper.ApplyRoundedCorners(valueBorder, 8);

        var minusButton = new Button
        {
            Text = "−",
            FontFamily = "Vazirmatn-Bold",
            FontSize = 18,
            BackgroundColor = StoreSidebarHelper.Wax,
            TextColor = StoreSidebarHelper.Ink,
            CornerRadius = 8,
            MinimumWidthRequest = 44,
            MinimumHeightRequest = 42,
            Padding = 0
        };

        rowGrid.Add(keyBorder, 0, 0);
        rowGrid.Add(valueBorder, 1, 0);
        rowGrid.Add(minusButton, 2, 0);

        var binding = new CustomFieldRowBinding(rowGrid, keyEntry, valueEntry);
        minusButton.Clicked += (_, _) =>
        {
            _editCustomFieldRows.Remove(binding);
            EditCustomFieldsStack.Children.Remove(rowGrid);
        };

        EditCustomFieldsStack.Add(rowGrid);
        _editCustomFieldRows.Add(binding);
    }

    private void OnRemoveMandatoryRowClicked(object? sender, EventArgs e)
    {
        ShowStatus("فیلدهای «نام کالا»، «قیمت» و «تعداد در انبار» الزامی هستند و بسته نمی‌شوند.", isError: true);
    }

    private void OnHideTypeRowClicked(object? sender, EventArgs e)
    {
        CreateTypeEntry.Text = string.Empty;
        CreateTypeRow.IsVisible = false;
        UpdateRestoreHiddenButton();
    }

    private void OnHideColorRowClicked(object? sender, EventArgs e)
    {
        CreateColorEntry.Text = string.Empty;
        CreateColorRow.IsVisible = false;
        UpdateRestoreHiddenButton();
    }

    private void OnHidePurchasePriceRowClicked(object? sender, EventArgs e)
    {
        CreatePurchasePriceEntry.Text = string.Empty;
        CreatePurchasePriceRow.IsVisible = false;
        UpdateRestoreHiddenButton();
    }

    private void OnHideTagRowClicked(object? sender, EventArgs e)
    {
        CreateTagEntry.Text = string.Empty;
        CreateTagRow.IsVisible = false;
        UpdateRestoreHiddenButton();
    }

    private void OnHideLegacyCodeRowClicked(object? sender, EventArgs e)
    {
        CreateLegacyCodeEntry.Text = string.Empty;
        CreateLegacyCodeRow.IsVisible = false;
        UpdateRestoreHiddenButton();
    }

    private void OnRestoreHiddenFieldsClicked(object? sender, EventArgs e)
    {
        CreateTypeRow.IsVisible = true;
        CreateColorRow.IsVisible = true;
        CreatePurchasePriceRow.IsVisible = true;
        CreateTagRow.IsVisible = true;
        CreateLegacyCodeRow.IsVisible = true;
        UpdateRestoreHiddenButton();
    }

    private void UpdateRestoreHiddenButton()
    {
        RestoreHiddenFieldsButton.IsVisible =
            !CreateTypeRow.IsVisible ||
            !CreateColorRow.IsVisible ||
            !CreatePurchasePriceRow.IsVisible ||
            !CreateTagRow.IsVisible ||
            !CreateLegacyCodeRow.IsVisible;
    }

    private void HighlightMandatoryBorders()
    {
        CreateNameBorder.Stroke = string.IsNullOrWhiteSpace(CreateNameEntry.Text)
            ? StoreSidebarHelper.Review
            : StoreSidebarHelper.BorderTan;
        CreatePriceBorder.Stroke = string.IsNullOrWhiteSpace(CreatePriceEntry.Text)
            ? StoreSidebarHelper.Review
            : StoreSidebarHelper.BorderTan;
        CreateStockBorder.Stroke = string.IsNullOrWhiteSpace(CreateStockEntry.Text)
            ? StoreSidebarHelper.Review
            : StoreSidebarHelper.BorderTan;
    }

    private async void OnCreateSaveClicked(object? sender, EventArgs e) =>
        await SaveCreatedProductAsync(focusNextAfterSave: false);

    private async void OnCreateSaveAndNextClicked(object? sender, EventArgs e) =>
        await SaveCreatedProductAsync(focusNextAfterSave: true);

    private async Task SaveCreatedProductAsync(bool focusNextAfterSave)
    {
        HighlightMandatoryBorders();
        if (!HubProductEditorDataSource.TryValidateCreateForm(
                CreateNameEntry.Text,
                CreatePriceEntry.Text,
                CreateStockEntry.Text,
                CreatePurchasePriceRow.IsVisible ? CreatePurchasePriceEntry.Text : null,
                CreateTagRow.IsVisible ? CreateTagEntry.Text : null,
                out var unitPriceRials,
                out var initialStockMillis,
                out var purchasePriceRials,
                out var productTagNumber,
                out var validationError))
        {
            ShowStatus(validationError, isError: true);
            return;
        }

        // Preserve exact visual row order inside CreateRowsStack per UX spec §4 ("ترتیب‌دار").
        var orderedCustomRows = _customFieldRows
            .OrderBy(r => CreateRowsStack.Children.IndexOf(r.RowGrid))
            .ToArray();

        var operatorFields = new List<ProductOperatorField>();
        foreach (var custom in orderedCustomRows)
        {
            var key = custom.KeyEntry.Text?.Trim();
            var val = custom.ValueEntry.Text?.Trim();
            if (string.IsNullOrEmpty(key) && string.IsNullOrEmpty(val))
            {
                continue;
            }

            if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(val))
            {
                ShowStatus("برای هر فیلد اضافه‌شده، هم «نام فیلد» و هم «مقدار» باید پر شود یا هر دو خالی بماند.", isError: true);
                return;
            }

            operatorFields.Add(new ProductOperatorField(key, val));
        }

        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        if (!HasValidSettings(_settings))
        {
            ShowStatus("تنظیمات اتصال به هاب و توکن نشست لازم است.", isError: true);
            return;
        }

        CreateSaveButton.IsEnabled = false;
        CreateSaveAndNextButton.IsEnabled = false;
        try
        {
            var source = new HubProductEditorDataSource(_httpClient, _settings!);
            var request = new ProductEditorCreateRequest(
                Name: CreateNameEntry.Text!.Trim(),
                UnitPriceRials: unitPriceRials,
                InitialStockMillis: initialStockMillis,
                Type: CreateTypeRow.IsVisible ? CreateTypeEntry.Text : null,
                Color: CreateColorRow.IsVisible ? CreateColorEntry.Text : null,
                PurchasePriceRials: purchasePriceRials,
                ProductTagNumber: productTagNumber,
                OperatorFields: operatorFields,
                GroupId: GetEffectiveSelectedGroupId(CreateGroupPicker, CreateSubGroupPicker, isEdit: false),
                Barcode: CreateLegacyCodeRow.IsVisible ? CreateLegacyCodeEntry.Text : null);

            ProductEditorCreateResult created;
            try
            {
                created = await source.CreateProductDetailedAsync(request);
            }
            catch (ProductNearDuplicateException nearDup)
            {
                var confirmNear = await KandooDialog.ShowAsync(
                    this,
                    "هشدار کالای مشابه",
                    $"{nearDup.Message}\nآیا این کالا مجزا است و می‌خواهید با وجود تشابه ثبت شود؟",
                    "بله، ثبت شود",
                    "انصراف");
                if (!confirmNear)
                {
                    ShowStatus(nearDup.Message, isError: true);
                    return;
                }

                created = await source.CreateProductDetailedAsync(
                    request with { AcknowledgedCandidateId = nearDup.CandidateProductId });
            }

            var assignedTagText = created.ProductTagNumber is long tag
                ? $"با تگ رقمی {tag}"
                : $"با شناسه {created.ProductId}";
            ShowStatus($"کالا {assignedTagText} با موفقیت ثبت شد.", isError: false);

            CreateNameEntry.Text = string.Empty;
            CreateTypeEntry.Text = string.Empty;
            CreateColorEntry.Text = string.Empty;
            CreatePriceEntry.Text = string.Empty;
            CreatePurchasePriceEntry.Text = string.Empty;
            CreateTagEntry.Text = string.Empty;
            CreateStockEntry.Text = string.Empty;
            CreateLegacyCodeEntry.Text = string.Empty;
            foreach (var custom in _customFieldRows)
            {
                custom.KeyEntry.Text = string.Empty;
                custom.ValueEntry.Text = string.Empty;
            }

            HighlightMandatoryBordersToDefault();
            if (focusNextAfterSave)
            {
                CreateNameEntry.Focus();
            }
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _lastError = StorePageDiagnostics.RecordPageError(nameof(ProductEditorPage), exception, _settings);
            ShowStatus($"ثبت کالا ناموفق بود: {exception.Message}", isError: true, allowCopyError: true);
        }
        finally
        {
            CreateSaveButton.IsEnabled = true;
            CreateSaveAndNextButton.IsEnabled = true;
        }
    }

    private void HighlightMandatoryBordersToDefault()
    {
        CreateNameBorder.Stroke = StoreSidebarHelper.BorderTan;
        CreatePriceBorder.Stroke = StoreSidebarHelper.BorderTan;
        CreateStockBorder.Stroke = StoreSidebarHelper.BorderTan;
    }

    private async void OnEditSaveClicked(object? sender, EventArgs e)
    {
        if (_editingProduct is null)
            return;

        if (string.IsNullOrWhiteSpace(EditNameEntry.Text))
        {
            ShowStatus("نام کالا الزامی است.", isError: true);
            return;
        }

        var normalizedPrice = HubConnectionResolver.NormalizeAsciiDigits(EditPriceEntry.Text);
        if (string.IsNullOrWhiteSpace(normalizedPrice) ||
            !long.TryParse(normalizedPrice, NumberStyles.Integer, CultureInfo.InvariantCulture, out var unitPriceRials) ||
            unitPriceRials < 0)
        {
            ShowStatus("قیمت فروش باید عدد صحیح غیرمنفی باشد.", isError: true);
            return;
        }

        long? purchasePriceRials = null;
        var normalizedPurchase = HubConnectionResolver.NormalizeAsciiDigits(EditPurchasePriceEntry.Text);
        if (!string.IsNullOrWhiteSpace(normalizedPurchase))
        {
            if (!long.TryParse(normalizedPurchase, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedPurchase) ||
                parsedPurchase < 0)
            {
                ShowStatus("قیمت خرید معتبر نیست.", isError: true);
                return;
            }

            purchasePriceRials = parsedPurchase;
        }

        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        if (!HasValidSettings(_settings))
        {
            ShowStatus("تنظیمات اتصال به هاب و توکن نشست لازم است.", isError: true);
            return;
        }

        EditSaveButton.IsEnabled = false;
        try
        {
            var editedCustomFields = new List<ProductOperatorField>();
            foreach (var custom in _editCustomFieldRows
                         .OrderBy(r => EditCustomFieldsStack.Children.IndexOf(r.RowGrid)))
            {
                var key = custom.KeyEntry.Text?.Trim();
                var val = custom.ValueEntry.Text?.Trim();
                if (string.IsNullOrEmpty(key) && string.IsNullOrEmpty(val))
                {
                    continue;
                }

                if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(val))
                {
                    ShowStatus("برای هر فیلد دلخواه فروشگاه، هم «نام فیلد» و هم «مقدار» باید پر شود یا هر دو خالی بماند.", isError: true);
                    return;
                }

                editedCustomFields.Add(new ProductOperatorField(key, val));
            }

            var mergedFields = HubProductEditorDataSource.MergeSavedOperatorFields(
                editedCustomFields,
                preserveUnconfirmedStockMarker: _stockUnconfirmed);

            var source = new HubProductEditorDataSource(_httpClient, _settings!);
            var selectedGroupId = GetEffectiveSelectedGroupId(EditGroupPicker, EditSubGroupPicker, isEdit: true);
            var updated = await source.UpdateProductDetailedAsync(new ProductEditorUpdateRequest(
                ProductId: _editingProduct.ProductId,
                BaseVersion: _currentVersion,
                Name: EditNameEntry.Text.Trim(),
                Type: EditTypeEntry.Text,
                IncludeType: true,
                Color: EditColorEntry.Text,
                IncludeColor: true,
                UnitPriceRials: unitPriceRials,
                PurchasePriceRials: purchasePriceRials,
                IncludePurchasePrice: true,
                OperatorFields: mergedFields,
                GroupId: selectedGroupId,
                UnassignGroup: EditGroupPicker.SelectedIndex == 0 && _editingProduct.GroupId is not null));

            _currentVersion = updated.Version;
            _currentOperatorFields = mergedFields;
            if (updated.StockMillis is long stockMillis)
            {
                _currentStockMillis = stockMillis;
                UpdateCurrentStockLabel();
            }

            ShowStatus("تغییرات کالا با موفقیت در هاب ذخیره شد.", isError: false);
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _lastError = StorePageDiagnostics.RecordPageError(nameof(ProductEditorPage), exception, _settings);
            ShowStatus($"ذخیرهٔ کالا ناموفق بود: {exception.Message}", isError: true, allowCopyError: true);
        }
        finally
        {
            EditSaveButton.IsEnabled = true;
        }
    }

    private async void OnRecordStockAdjustmentClicked(object? sender, EventArgs e)
    {
        if (_editingProduct is null)
            return;

        if (!HubProductEditorDataSource.TryValidateStockAdjustment(
                _currentStockMillis,
                StockDeltaEntry.Text,
                StockReasonEntry.Text,
                out var nextStockMillis,
                out var deltaMillis,
                out var validationError))
        {
            ShowStatus(validationError, isError: true);
            return;
        }

        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        if (!HasValidSettings(_settings))
        {
            ShowStatus("تنظیمات اتصال به هاب و توکن نشست لازم است.", isError: true);
            return;
        }

        RecordStockAdjustmentButton.IsEnabled = false;
        try
        {
            var source = new HubProductEditorDataSource(_httpClient, _settings!);
            var hadUnconfirmedFieldMarker = _stockUnconfirmed ||
                                            HubProductEditorDataSource.HasUnconfirmedStockMarker(_currentOperatorFields);
            var confirmedFields = hadUnconfirmedFieldMarker
                ? HubProductEditorDataSource.StripUnconfirmedStockMarker(_currentOperatorFields)
                : null;
            var hadUnconfirmedSpecMarker =
                HubProductEditorDataSource.HasUnconfirmedStockSpecificationMarker(_currentSpecification);
            var cleanedSpecification = hadUnconfirmedSpecMarker
                ? HubProductEditorDataSource.StripUnconfirmedStockSpecificationMarker(_currentSpecification)
                : null;

            var updated = await source.UpdateProductDetailedAsync(new ProductEditorUpdateRequest(
                ProductId: _editingProduct.ProductId,
                BaseVersion: _currentVersion,
                StockMillis: nextStockMillis,
                OperatorFields: confirmedFields,
                Specification: cleanedSpecification,
                IncludeSpecification: hadUnconfirmedSpecMarker));

            _currentVersion = updated.Version;
            _currentStockMillis = updated.StockMillis ?? nextStockMillis;
            if (confirmedFields is not null)
            {
                _currentOperatorFields = confirmedFields;
            }

            if (hadUnconfirmedSpecMarker)
            {
                _currentSpecification = cleanedSpecification;
            }

            _stockUnconfirmed = false;
            UpdateCurrentStockLabel();
            StockDeltaEntry.Text = string.Empty;
            StockReasonEntry.Text = string.Empty;

            ShowStatus(
                $"رویداد تغییر موجودی ({HubConnectionResolver.FormatSignedStockDelta(deltaMillis)}) ثبت شد. موجودی جدید: {HubConnectionResolver.FormatStockMillis(_currentStockMillis)}.",
                isError: false);
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _lastError = StorePageDiagnostics.RecordPageError(nameof(ProductEditorPage), exception, _settings);
            ShowStatus($"ثبت تغییر موجودی ناموفق بود: {exception.Message}", isError: true, allowCopyError: true);
        }
        finally
        {
            RecordStockAdjustmentButton.IsEnabled = true;
        }
    }

    private async void OnCopyErrorClicked(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_lastError))
        {
            return;
        }

        try
        {
            await Clipboard.Default.SetTextAsync(_lastError);
            CopyErrorButton.Text = "گزارش کپی شد";
        }
        catch (Exception)
        {
            CopyErrorButton.Text = HubServiceMessages.CopyReportFailed;
        }
    }

    private async void OnBackToCatalogClicked(object? sender, EventArgs e)
    {
        await Navigation.PopAsync();
    }

    private void UpdateCurrentStockLabel()
    {
        var unconfirmedNote = _stockUnconfirmed
            ? " · وضعیت: موجودی تأییدنشده (با ثبت تغییر تأیید می‌شود)"
            : string.Empty;
        CurrentStockBadgeLabel.Text =
            $"موجودی فعلی: {HubConnectionResolver.FormatStockMillis(_currentStockMillis)}{unconfirmedNote}";
    }

    private void ShowStatus(string message, bool isError, bool allowCopyError = false)
    {
        StatusLabel.IsVisible = true;
        StatusLabel.Text = message;
        StatusLabel.TextColor = isError ? StoreSidebarHelper.Review : StoreSidebarHelper.Green;
        CopyErrorButton.IsVisible = allowCopyError && !string.IsNullOrWhiteSpace(_lastError);
        if (CopyErrorButton.IsVisible)
        {
            CopyErrorButton.Text = "کپی گزارش خطا";
        }
    }

    private static bool HasValidSettings(HubConnectionSettings? settings) =>
        settings is not null &&
        !string.IsNullOrWhiteSpace(settings.BaseUrl) &&
        settings.StoreId != Guid.Empty &&
        !string.IsNullOrWhiteSpace(settings.SessionToken);

    private static bool IsExpected(Exception exception) => exception is ArgumentException or
        FormatException or HttpRequestException or JsonException or InvalidOperationException or
        TaskCanceledException or CryptographicException;

    private sealed record CustomFieldRowBinding(Grid RowGrid, Entry KeyEntry, Entry ValueEntry);
}
