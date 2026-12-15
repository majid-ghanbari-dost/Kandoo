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
    // M-028 §7: the optional quick choice picked next to the quantity (null = no reason).
    private string? _selectedStockReasonCode;
    private bool _popoverIsEdit;
    private bool _popoverIsSubgroup;
    // M-031 §2: snapshot of the form when it was filled, so leaving with unsaved edits can ask
    // «تغییرات ذخیره‌نشده دارید» instead of silently dropping the operator's work.
    private IReadOnlyList<string?> _formBaseline = Array.Empty<string?>();

    // M-026 §2: rows built at runtime (custom fields) must follow the theme. A fixed white box
    // on a dark card was one of the two defects the PO photographed. Main's #128 turned these
    // into the shared StoreSidebarHelper.FieldBackground / FieldBorder / FieldText /
    // FieldPlaceholder accessors, so this page no longer keeps a private copy of the ladder.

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

        KandooTopBar.SetLeaveGuard(this, ConfirmLeaveAsync);
        KandooTopBar.SetEscapeInterceptor(this, CloseOpenPopoverOnEscape);
        ResetFormBaseline();
    }

    /// <summary>
    /// M-031 §2 — the fields that make the form "dirty". Only the section the operator can see is
    /// compared, so the hidden mode's default values never look like an unsaved edit.
    /// </summary>
    private IReadOnlyList<string?> CaptureFormValues()
    {
        var values = new List<string?>();
        bool edit = _editingProduct is not null;
        if (edit)
        {
            values.Add(EditNameEntry.Text);
            values.Add(EditTypeEntry.Text);
            values.Add(EditColorEntry.Text);
            values.Add(EditPriceEntry.Text);
            values.Add(EditPurchasePriceEntry.Text);
            values.Add(EditBarcodeEntry.Text);
            values.Add(SelectedPickerText(EditGroupPicker));
            values.Add(SelectedPickerText(EditSubGroupPicker));
            foreach (var custom in _editCustomFieldRows)
            {
                values.Add(custom.KeyEntry.Text);
                values.Add(custom.ValueEntry.Text);
            }
        }
        else
        {
            values.Add(CreateNameEntry.Text);
            values.Add(CreateTypeEntry.Text);
            values.Add(CreateColorEntry.Text);
            values.Add(CreatePriceEntry.Text);
            values.Add(CreatePurchasePriceEntry.Text);
            values.Add(CreateTagEntry.Text);
            values.Add(CreateStockEntry.Text);
            values.Add(CreateLegacyCodeEntry.Text);
            values.Add(SelectedPickerText(CreateGroupPicker));
            values.Add(SelectedPickerText(CreateSubGroupPicker));
            foreach (var custom in _customFieldRows)
            {
                values.Add(custom.KeyEntry.Text);
                values.Add(custom.ValueEntry.Text);
            }
        }

        return values;
    }

    /// <summary>M-031 §2: Esc closes the inline group popover before it navigates back.</summary>
    private bool CloseOpenPopoverOnEscape()
    {
        bool closed = false;
        if (CreateGroupPopover.IsVisible)
        {
            CreateGroupPopover.IsVisible = false;
            closed = true;
        }

        if (EditGroupPopover.IsVisible)
        {
            EditGroupPopover.IsVisible = false;
            closed = true;
        }

        return closed;
    }

    private static string? SelectedPickerText(Picker? picker) =>
        picker is null || picker.SelectedIndex < 0 ? null : picker.SelectedItem as string;

    private void ResetFormBaseline() => _formBaseline = CaptureFormValues();

    /// <summary>M-031 §2: «تغییرات ذخیره‌نشده دارید» — «ماندن» stays, «خروج بدون ذخیره» leaves.</summary>
    private async Task<bool> ConfirmLeaveAsync()
    {
        if (!FormDirtyState.HasChanges(_formBaseline, CaptureFormValues()))
        {
            return true;
        }

        return await KandooDialog.ShowAsync(
            this,
            "تغییرات ذخیره‌نشده دارید",
            "اگر اکنون برگردید، تغییرات این فرم ذخیره نمی‌شوند.",
            "خروج بدون ذخیره",
            "ماندن");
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
        EditBarcodeEntry.Text = product.Barcode ?? string.Empty;

        _editCustomFieldRows.Clear();
        EditCustomFieldsStack.Children.Clear();
        foreach (var field in HubProductEditorDataSource.FilterEditableOperatorFields(_currentOperatorFields))
        {
            InsertEditCustomFieldRow(field.Key, field.Value);
        }

        _selectedStockReasonCode = null;
        StyleStockReasonChips();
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
            EditTypeBorder, EditColorBorder, EditBarcodeBorder, EditGroupBorder, EditSubGroupBorder,
            StockDeltaBorder
        };
        foreach (var border in inputBorders)
        {
            StoreSidebarHelper.ApplyRoundedCorners(border, 8);
        }

        // M-028 §7: the chips are pills and the unselected state is the honest default.
        StyleStockReasonChips();
    }

    private IReadOnlyList<Button> StockReasonChips =>
        new[] { StockReasonReceiptChip, StockReasonCountChip, StockReasonDamageChip, StockReasonCorrectionChip };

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
        // M-028 §4: the scanner's Enter only moves the cursor. It must not save the form.
        CreateLegacyCodeEntry.Completed += (_, _) => CreateGroupPicker.Focus();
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
        UpdateGroupControlState(isEdit: false);
        UpdateGroupControlState(isEdit: true);
        // The cascade fill is part of "what the operator was shown", not an edit.
        ResetFormBaseline();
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
        // M-026 §1: in the form the empty choices read «بدون گروه» / «بدون زیرگروه».
        // The word «همه» belongs to the list filters only.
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
        // The subgroup field stays disabled until a group is selected, whatever the group has
        // inside it (M-026 §1), so an operator never sees an empty subgroup box that looks usable.
        subPicker.IsEnabled = selectedRootGroupId is not null;
    }

    private void OnCreateGroupChanged(object? sender, EventArgs e)
    {
        var rootId = GetSelectedRootGroupId(CreateGroupPicker);
        RefreshSubGroupPicker(rootId, CreateSubGroupPicker, selectedSubGroupId: null, isEdit: false);
        UpdateGroupControlState(isEdit: false);
    }

    private void OnEditGroupChanged(object? sender, EventArgs e)
    {
        var rootId = GetSelectedRootGroupId(EditGroupPicker);
        RefreshSubGroupPicker(rootId, EditSubGroupPicker, selectedSubGroupId: null, isEdit: true);
        UpdateGroupControlState(isEdit: true);
    }

    /// <summary>M-026 §1: the subgroup field and «+ زیرگروه» are dimmed until a group is selected.</summary>
    private void UpdateGroupControlState(bool isEdit)
    {
        var rootId = GetSelectedRootGroupId(isEdit ? EditGroupPicker : CreateGroupPicker);
        var hasGroup = rootId is not null;
        if (isEdit)
        {
            EditSubGroupPicker.IsEnabled = hasGroup;
            EditNewSubgroupButton.IsEnabled = hasGroup;
            EditGroupHint.IsVisible = !hasGroup;
        }
        else
        {
            CreateSubGroupPicker.IsEnabled = hasGroup;
            CreateNewSubgroupButton.IsEnabled = hasGroup;
            CreateGroupHint.IsVisible = !hasGroup;
        }
    }

    // «+ گروه» always creates a TOP-LEVEL group, whatever is selected (M-026 §1).
    private void OnCreateNewGroupClicked(object? sender, EventArgs e) => OpenGroupPopover(isEdit: false, isSubgroup: false);

    private void OnEditNewGroupClicked(object? sender, EventArgs e) => OpenGroupPopover(isEdit: true, isSubgroup: false);

    // «+ زیرگروه» creates a child of the group selected right now; the button is disabled otherwise.
    private void OnCreateNewSubgroupClicked(object? sender, EventArgs e) => OpenGroupPopover(isEdit: false, isSubgroup: true);

    private void OnEditNewSubgroupClicked(object? sender, EventArgs e) => OpenGroupPopover(isEdit: true, isSubgroup: true);

    private void OpenGroupPopover(bool isEdit, bool isSubgroup)
    {
        _popoverIsEdit = isEdit;
        _popoverIsSubgroup = isSubgroup;

        var parentId = isSubgroup ? GetSelectedRootGroupId(isEdit ? EditGroupPicker : CreateGroupPicker) : null;
        if (isSubgroup && parentId is null)
        {
            UpdateGroupControlState(isEdit);
            return;
        }

        var parentName = parentId is null
            ? null
            : _rootGroups.FirstOrDefault(group => string.Equals(group.GroupId, parentId, StringComparison.Ordinal))?.LeafName;

        var title = isSubgroup
            ? (string.IsNullOrWhiteSpace(parentName) ? "زیرگروه تازه" : $"زیرگروه تازه در «{parentName}»")
            : "گروه تازه (سطح اول)";
        var entry = isEdit ? EditGroupNameEntry : CreateGroupNameEntry;
        var error = isEdit ? EditGroupPopoverError : CreateGroupPopoverError;
        var popover = isEdit ? EditGroupPopover : CreateGroupPopover;
        // The host grid mirrors the actual group/subgroup row. Place the popover in the
        // exact field column that opened it; no RTL-sensitive hard-coded pixel margins.
        Grid.SetColumn(popover, isSubgroup ? 3 : 1);
        Grid.SetColumnSpan(popover, 2);

        (isEdit ? EditGroupPopoverTitle : CreateGroupPopoverTitle).Text = title;
        entry.Text = string.Empty;
        error.Text = string.Empty;
        error.IsVisible = false;
        popover.IsVisible = true;
        entry.Focus();
    }

    private void OnCreateGroupNameCompleted(object? sender, EventArgs e) => SaveGroupFromPopover();

    private void OnEditGroupNameCompleted(object? sender, EventArgs e) => SaveGroupFromPopover();

    private void OnCreateGroupNameConfirmClicked(object? sender, EventArgs e) => SaveGroupFromPopover();

    private void OnEditGroupNameConfirmClicked(object? sender, EventArgs e) => SaveGroupFromPopover();

    private void OnCreateGroupCancelClicked(object? sender, EventArgs e) => CloseGroupPopover(isEdit: false);

    private void OnEditGroupCancelClicked(object? sender, EventArgs e) => CloseGroupPopover(isEdit: true);

    private void CloseGroupPopover(bool isEdit)
    {
        (isEdit ? EditGroupPopover : CreateGroupPopover).IsVisible = false;
        (isEdit ? EditGroupPopoverError : CreateGroupPopoverError).IsVisible = false;
        (isEdit ? EditGroupNameEntry : CreateGroupNameEntry).Text = string.Empty;
    }

    private async void SaveGroupFromPopover()
    {
        var isEdit = _popoverIsEdit;
        var isSubgroup = _popoverIsSubgroup;
        var entry = isEdit ? EditGroupNameEntry : CreateGroupNameEntry;
        var error = isEdit ? EditGroupPopoverError : CreateGroupPopoverError;
        var rootPicker = isEdit ? EditGroupPicker : CreateGroupPicker;

        var parentId = isSubgroup ? GetSelectedRootGroupId(rootPicker) : null;
        if (isSubgroup && parentId is null)
        {
            UpdateGroupControlState(isEdit);
            return;
        }

        var siblings = isSubgroup
            ? HubProductEditorDataSource.FilterSubGroups(_groupOptions, parentId).Select(group => group.LeafName)
            : _rootGroups.Select(group => group.LeafName);
        var message = ProductGroupNameRules.Validate(entry.Text, siblings);
        if (message is not null)
        {
            error.Text = message;
            error.IsVisible = true;
            return;
        }

        error.IsVisible = false;
        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        if (!HasValidSettings(_settings))
        {
            ShowStatus("برای تعریف گروه یا زیرگروه جدید، اتصال فعال به سرویس کندو لازم است.", isError: true);
            return;
        }

        var parentName = parentId is null
            ? null
            : _rootGroups.FirstOrDefault(group => string.Equals(group.GroupId, parentId, StringComparison.Ordinal))?.LeafName;

        try
        {
            var source = new HubProductEditorDataSource(_httpClient, _settings!);
            var created = await source.CreateGroupAsync(entry.Text!.Trim(), parentId, parentName);
            CloseGroupPopover(isEdit);
            await TryLoadGroupsAsync();
            // Auto-selection (M-026 §1): a new group becomes the selected group and clears the
            // subgroup; a new subgroup becomes the selected subgroup of the current group.
            if (isEdit)
            {
                PopulateCascadePickers(EditGroupPicker, EditSubGroupPicker, created.GroupId, isEdit: true);
                UpdateGroupControlState(isEdit: true);
            }
            else
            {
                PopulateCascadePickers(CreateGroupPicker, CreateSubGroupPicker, created.GroupId, isEdit: false);
                UpdateGroupControlState(isEdit: false);
            }

            ShowStatus(
                isSubgroup ? $"زیرگروه «{created.Name}» ثبت و انتخاب شد." : $"گروه «{created.Name}» ثبت و انتخاب شد.",
                isError: false);
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _lastError = StorePageDiagnostics.RecordPageError(nameof(ProductEditorPage), exception, _settings);
            ShowStatus($"ثبت گروه ناموفق بود.", isError: true, allowCopyError: true);
        }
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

        var keyEntry = new Entry
        {
            Text = initialKey,
            Placeholder = "[نام فیلد شما]",
            BackgroundColor = StoreSidebarHelper.FieldBackground,
            TextColor = StoreSidebarHelper.FieldText,
            PlaceholderColor = StoreSidebarHelper.FieldPlaceholder,
            FontFamily = "Vazirmatn-Bold",
            FontSize = 14,
            MinimumHeightRequest = 44
        };
        var keyBorder = new Border
        {
            BackgroundColor = StoreSidebarHelper.FieldBackground,
            Stroke = StoreSidebarHelper.FieldBorder,
            StrokeThickness = 1,
            Padding = new Thickness(6, 0),
            Content = keyEntry
        };
        StoreSidebarHelper.ApplyRoundedCorners(keyBorder, 8);

        var valueEntry = new Entry
        {
            Text = initialValue,
            Placeholder = "[مقدار]",
            BackgroundColor = StoreSidebarHelper.FieldBackground,
            TextColor = StoreSidebarHelper.FieldText,
            PlaceholderColor = StoreSidebarHelper.FieldPlaceholder,
            FontFamily = "Vazirmatn",
            FontSize = 16,
            MinimumHeightRequest = 44
        };
        var valueBorder = new Border
        {
            BackgroundColor = StoreSidebarHelper.FieldBackground,
            Stroke = StoreSidebarHelper.FieldBorder,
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
            BackgroundColor = StoreSidebarHelper.WaxSurface,
            TextColor = StoreSidebarHelper.FieldText,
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
            BackgroundColor = StoreSidebarHelper.WaxSurface,
            TextColor = StoreSidebarHelper.FieldText,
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
            TextColor = StoreSidebarHelper.FieldPlaceholder,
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
            BackgroundColor = StoreSidebarHelper.FieldBackground,
            TextColor = StoreSidebarHelper.FieldText,
            PlaceholderColor = StoreSidebarHelper.FieldPlaceholder,
            FontFamily = "Vazirmatn-Bold",
            FontSize = 14,
            MinimumHeightRequest = 42
        };
        var keyBorder = new Border
        {
            BackgroundColor = StoreSidebarHelper.FieldBackground,
            Stroke = StoreSidebarHelper.FieldBorder,
            StrokeThickness = 1,
            Padding = new Thickness(6, 0),
            Content = keyEntry
        };
        StoreSidebarHelper.ApplyRoundedCorners(keyBorder, 8);

        var valueEntry = new Entry
        {
            Text = initialValue,
            Placeholder = "[مقدار]",
            BackgroundColor = StoreSidebarHelper.FieldBackground,
            TextColor = StoreSidebarHelper.FieldText,
            PlaceholderColor = StoreSidebarHelper.FieldPlaceholder,
            FontFamily = "Vazirmatn",
            FontSize = 15,
            MinimumHeightRequest = 42
        };
        var valueBorder = new Border
        {
            BackgroundColor = StoreSidebarHelper.FieldBackground,
            Stroke = StoreSidebarHelper.FieldBorder,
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
            BackgroundColor = StoreSidebarHelper.WaxSurface,
            TextColor = StoreSidebarHelper.FieldText,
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
            ShowStatus("تنظیمات اتصال به سرویس کندو و توکن نشست لازم است.", isError: true);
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
            catch (ProductExactDuplicateException duplicate) when (!string.IsNullOrWhiteSpace(duplicate.CandidateProductId))
            {
                // M-028 §3: «این کالا قبلاً ثبت شده» plus a button that opens that product for editing.
                var openExisting = await KandooDialog.ShowAsync(
                    this,
                    "این کالا قبلاً ثبت شده است",
                    "کالایی با همین نام، نوع، رنگ و فیلدهای دلخواه در فروشگاه ثبت شده است. همان کالا را باز کنید و موجودی یا قیمت را تغییر دهید.",
                    "باز کردن برای ویرایش",
                    "بمانم");
                if (openExisting)
                {
                    await OpenExistingProductAsync(duplicate.CandidateProductId);
                }
                else
                {
                    ShowStatus("این کالا قبلاً ثبت شده است؛ برای تغییر آن، کالا را از فهرست باز کنید.", isError: true);
                }

                return;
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
            ResetFormBaseline();
            if (focusNextAfterSave)
            {
                // «ثبت و بعدی» stays on the form with cleared fields.
                CreateNameEntry.Focus();
            }
            else
            {
                // M-031 §2: «ثبت کالا» returns to the products list and marks the new row.
                ProductsPage.RequestHighlight(created.ProductId);
                await KandooTopBar.NavigateBackAsync(this);
            }
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _lastError = StorePageDiagnostics.RecordPageError(nameof(ProductEditorPage), exception, _settings);
            ShowStatus($"ثبت کالا ناموفق بود.", isError: true, allowCopyError: true);
        }
        finally
        {
            CreateSaveButton.IsEnabled = true;
            CreateSaveAndNextButton.IsEnabled = true;
        }
    }

    /// <summary>M-028 §3: the edit page for the product the Hub already has.</summary>
    private async Task OpenExistingProductAsync(string productId)
    {
        try
        {
            var source = new HubProductDataSource(_httpClient, _settings!);
            var rows = await source.LoadAllProductsAsync();
            var existing = rows.FirstOrDefault(row =>
                string.Equals(row.ProductId, productId, StringComparison.Ordinal));
            if (existing is null)
            {
                ShowStatus("کالای تکراری در فهرست پیدا نشد؛ فهرست کالاها را دوباره بارگذاری کنید.", isError: true);
                return;
            }

            await Navigation.PushAsync(new ProductEditorPage(_settings, existing));
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _lastError = StorePageDiagnostics.RecordPageError(nameof(ProductEditorPage), exception, _settings);
            ShowStatus("باز کردن کالای تکراری ناموفق بود.", isError: true);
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
            ShowStatus("تنظیمات اتصال به سرویس کندو و توکن نشست لازم است.", isError: true);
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
                UnassignGroup: EditGroupPicker.SelectedIndex == 0 && _editingProduct.GroupId is not null,
                Barcode: EditBarcodeEntry.Text,
                IncludeBarcode: true));

            _currentVersion = updated.Version;
            _currentOperatorFields = mergedFields;
            if (updated.StockMillis is long stockMillis)
            {
                _currentStockMillis = stockMillis;
                UpdateCurrentStockLabel();
            }

            ShowStatus("تغییرات کالا با موفقیت در سرویس کندو ذخیره شد.", isError: false);
            // M-031 §2: a successful edit returns to the list and marks the changed row.
            ResetFormBaseline();
            ProductsPage.RequestHighlight(_editingProduct.ProductId);
            await KandooTopBar.NavigateBackAsync(this);
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _lastError = StorePageDiagnostics.RecordPageError(nameof(ProductEditorPage), exception, _settings);
            ShowStatus($"ذخیرهٔ کالا ناموفق بود.", isError: true, allowCopyError: true);
        }
        finally
        {
            EditSaveButton.IsEnabled = true;
        }
    }

    /// <summary>M-028 §7: a quick choice is a toggle; tapping the chosen one again clears it.</summary>
    private void OnStockReasonChipClicked(object? sender, EventArgs e)
    {
        if (sender is not Button chip)
        {
            return;
        }

        var code = ReasonCodeForChip(chip);
        _selectedStockReasonCode = string.Equals(code, _selectedStockReasonCode, StringComparison.Ordinal)
            ? null
            : code;
        StyleStockReasonChips();
    }

    private string ReasonCodeForChip(Button chip)
    {
        var label = chip.Text ?? string.Empty;
        foreach (var (code, chipLabel) in StockEditReasons.Choices)
        {
            if (string.Equals(chipLabel, label, StringComparison.Ordinal))
            {
                return code;
            }
        }

        return StockEditReasons.ManualEdit;
    }

    private void StyleStockReasonChips()
    {
        foreach (var chip in StockReasonChips)
        {
            var selected = string.Equals(
                ReasonCodeForChip(chip), _selectedStockReasonCode, StringComparison.Ordinal);
            chip.BackgroundColor = selected ? StoreSidebarHelper.Honey : StoreSidebarHelper.Wax;
            chip.FontFamily = selected ? "Vazirmatn-Bold" : "Vazirmatn";
        }
    }

    private async void OnRecordStockAdjustmentClicked(object? sender, EventArgs e)
    {
        if (_editingProduct is null)
            return;

        // M-028 §7: no reason is required and nothing can interrupt the edit here.
        if (!HubProductEditorDataSource.TryValidateStockAdjustment(
                _currentStockMillis,
                StockDeltaEntry.Text,
                _selectedStockReasonCode,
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
            ShowStatus("تنظیمات اتصال به سرویس کندو و توکن نشست لازم است.", isError: true);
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
                StockReason: HubProductEditorDataSource.ResolveStockReason(_selectedStockReasonCode),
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
            _selectedStockReasonCode = null;
            StyleStockReasonChips();

            ShowStatus(
                $"رویداد تغییر موجودی ({HubConnectionResolver.FormatSignedStockDelta(deltaMillis)}) ثبت شد. موجودی جدید: {HubConnectionResolver.FormatStockMillis(_currentStockMillis)}.",
                isError: false);
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _lastError = StorePageDiagnostics.RecordPageError(nameof(ProductEditorPage), exception, _settings);
            ShowStatus($"ثبت تغییر موجودی ناموفق بود.", isError: true, allowCopyError: true);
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
        // M-031 §2: the in-page exit asks as well — «ماندن» keeps the operator on the
        // form. This restores the guard this PR carried since T-001 onto #118's
        // ConfirmLeaveAsync (flagged on #141; PM/C-DESIGN may veto with a 4-line revert).
        if (!await ConfirmLeaveAsync())
        {
            return;
        }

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
