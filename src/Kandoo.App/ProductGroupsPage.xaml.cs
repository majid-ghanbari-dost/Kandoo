using System.Security.Cryptography;
using System.Text.Json;

using Kandoo.App.Logic;

namespace Kandoo.App;

/// <summary>
/// M-028 §8 (PO ruling 2026-12-06): the «مدیریت گروه‌ها» screen reached from the products page.
/// Groups and subgroups are listed with their product counts, and each level can be created,
/// renamed and deleted on its own. Deleting a group moves its products (and its subgroups'
/// products) to «بدون گروه»; deleting a subgroup keeps its products in their group. The Hub owns
/// the rules, so a duplicate name at the same level is refused there and reported here.
/// </summary>
public partial class ProductGroupsPage : ContentPage
{
    private readonly HttpClient _httpClient = StoreSidebarHelper.CreateHubHttpClient();
    private HubConnectionSettings? _settings;
    private IReadOnlyList<GroupOption> _groups = Array.Empty<GroupOption>();
    private GroupEditorMode _editorMode = GroupEditorMode.None;
    private string? _editorGroupId;

    private enum GroupEditorMode
    {
        None,
        Rename,
        AddSubgroup
    }

    public ProductGroupsPage(HubConnectionSettings? settings = null)
    {
        _settings = HubConnectionResolver.Resolve(settings) ?? settings;
        InitializeComponent();
        StoreSidebarHelper.AttachSidebar(
            this,
            SidebarHost,
            StoreSidebarSection.Products,
            () => _settings);
        StoreSidebarHelper.ApplyRoundedCorners(CreateGroupCard, 16);
        StoreSidebarHelper.ApplyRoundedCorners(EditorCard, 16);
        StoreSidebarHelper.ApplyRoundedCorners(GroupsCard, 16);
        StoreSidebarHelper.ApplyRoundedCorners(EmptyState, 16);
        StoreSidebarHelper.ApplyRoundedCorners(CreateGroupNameBorder, 8);
        StoreSidebarHelper.ApplyRoundedCorners(EditorNameBorder, 8);

        StatusLabel.Text = HasValidSettings(_settings)
            ? "آماده بارگذاری گروه‌ها."
            : "تنظیمات اتصال به هاب یافت نشد؛ ابتدا راه‌اندازی یا جفت‌سازی را انجام دهید.";
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        if (HasValidSettings(_settings))
        {
            await LoadGroupsAsync();
        }
    }

    private async void OnBackToProductsClicked(object? sender, EventArgs e) =>
        await Navigation.PopAsync();

    private HubProductEditorDataSource Source => new(_httpClient, _settings!);

    private async Task LoadGroupsAsync()
    {
        if (!HasValidSettings(_settings))
        {
            StatusLabel.Text = "تنظیمات اتصال به هاب و نشست دستگاه لازم است.";
            return;
        }

        try
        {
            _groups = await Source.LoadGroupOptionsAsync();
            RenderGroups();
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            StorePageDiagnostics.RecordPageError(nameof(ProductGroupsPage), exception, _settings);
            _groups = Array.Empty<GroupOption>();
            GroupsStack.Children.Clear();
            GroupsCard.IsVisible = false;
            EmptyState.IsVisible = true;
            EmptyStateLabel.Text = "دریافت گروه‌ها از هاب ناموفق بود. «بازگشت به کالاها» و سپس «بروزرسانی» را امتحان کنید.";
            StatusLabel.Text = "خطا در دریافت گروه‌ها.";
        }
    }

    private void RenderGroups()
    {
        GroupsStack.Children.Clear();
        var roots = HubProductEditorDataSource.FilterRootGroups(_groups);
        var hasGroups = roots.Count > 0;
        GroupsCard.IsVisible = hasGroups;
        EmptyState.IsVisible = !hasGroups;
        EmptyStateLabel.Text = "هنوز گروهی ساخته نشده است. با «+ گروه» اولین گروه را بسازید.";

        foreach (var root in roots)
        {
            var subgroups = HubProductEditorDataSource.FilterSubGroups(_groups, root.GroupId);
            GroupsStack.Children.Add(BuildDivider());
            GroupsStack.Children.Add(BuildGroupRow(root, subgroups, isSubgroup: false));
            foreach (var subgroup in subgroups)
            {
                GroupsStack.Children.Add(BuildDivider());
                GroupsStack.Children.Add(BuildGroupRow(subgroup, Array.Empty<GroupOption>(), isSubgroup: true));
            }
        }

        GroupsSummaryLabel.Text = hasGroups
            ? FormattableString.Invariant(
                $"{roots.Count} گروه و {_groups.Count - roots.Count} زیرگروه. دو سطح: گروه و زیرگروه.")
            : "دو سطح: گروه و زیرگروه. کالاهای یک گروه حذف‌شده به «بدون گروه» منتقل می‌شوند؛ کالاهای یک زیرگروه حذف‌شده در گروه خود می‌مانند.";
    }

    private static View BuildDivider() => new BoxView
    {
        HeightRequest = 1,
        Color = StoreSidebarHelper.DividerCream
    };

    private View BuildGroupRow(GroupOption group, IReadOnlyList<GroupOption> subgroups, bool isSubgroup)
    {
        var grid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(new GridLength(isSubgroup ? 40 : 0)),
                new ColumnDefinition(new GridLength(2, GridUnitType.Star)),
                new ColumnDefinition(new GridLength(150)),
                new ColumnDefinition(new GridLength(320))
            },
            Padding = new Thickness(16, 12),
            ColumnSpacing = 8
        };

        grid.Add(new Label
        {
            Text = isSubgroup ? "زیرگروه" : "گروه",
            FontFamily = "Vazirmatn",
            FontSize = 12.5,
            TextColor = RowMuted,
            VerticalOptions = LayoutOptions.Center
        }, 0, 0);

        var nameStack = new VerticalStackLayout
        {
            Spacing = 2,
            VerticalOptions = LayoutOptions.Center
        };
        nameStack.Add(new Label
        {
            Text = isSubgroup ? $"   {group.LeafName}" : group.LeafName,
            FontFamily = "Vazirmatn-Bold",
            FontSize = 15,
            TextColor = RowInk
        });
        if (!isSubgroup && subgroups.Count > 0)
        {
            nameStack.Add(new Label
            {
                Text = FormattableString.Invariant($"{subgroups.Count} زیرگروه"),
                FontFamily = "Vazirmatn",
                FontSize = 12,
                TextColor = RowMuted
            });
        }

        grid.Add(nameStack, 1, 0);

        // The count the confirmation shows: the group itself plus everything its subgroups hold.
        var productCount = group.ProductCount + subgroups.Sum(child => child.ProductCount);
        grid.Add(new Label
        {
            Text = FormattableString.Invariant($"{productCount} کالا"),
            FontFamily = "Vazirmatn",
            FontSize = 14,
            TextColor = RowMuted,
            VerticalOptions = LayoutOptions.Center
        }, 2, 0);

        var actions = new HorizontalStackLayout
        {
            Spacing = 6,
            VerticalOptions = LayoutOptions.Center
        };
        actions.Add(SmallButton("تغییر نام", () => BeginRename(group)));
        if (!isSubgroup)
        {
            actions.Add(SmallButton("+ زیرگروه", () => BeginAddSubgroup(group)));
        }

        actions.Add(SmallButton("حذف", () => _ = ConfirmDeleteAsync(group, productCount, isSubgroup)));
        grid.Add(actions, 3, 0);

        return grid;
    }

    private static Button SmallButton(string text, Action onClick)
    {
        var button = new Button
        {
            Text = text,
            FontFamily = "Vazirmatn-Bold",
            FontSize = 13,
            BackgroundColor = StoreSidebarHelper.Wax,
            TextColor = StoreSidebarHelper.Ink,
            CornerRadius = 8,
            MinimumHeightRequest = 38,
            Padding = new Thickness(10, 4),
            VerticalOptions = LayoutOptions.Center
        };
        button.Clicked += (_, _) => onClick();
        return button;
    }

    private void BeginRename(GroupOption group)
    {
        _editorMode = GroupEditorMode.Rename;
        _editorGroupId = group.GroupId;
        EditorTitleLabel.Text = $"تغییر نام «{group.LeafName}»";
        EditorNameEntry.Text = group.LeafName;
        EditorCard.IsVisible = true;
        EditorNameEntry.Focus();
    }

    private void BeginAddSubgroup(GroupOption root)
    {
        _editorMode = GroupEditorMode.AddSubgroup;
        _editorGroupId = root.GroupId;
        EditorTitleLabel.Text = $"زیرگروه تازه در «{root.LeafName}»";
        EditorNameEntry.Text = string.Empty;
        EditorCard.IsVisible = true;
        EditorNameEntry.Focus();
    }

    private void CloseEditor()
    {
        _editorMode = GroupEditorMode.None;
        _editorGroupId = null;
        EditorCard.IsVisible = false;
        EditorNameEntry.Text = string.Empty;
    }

    private void OnEditorCancelClicked(object? sender, EventArgs e) => CloseEditor();

    private async void OnEditorSaveClicked(object? sender, EventArgs e)
    {
        var name = EditorNameEntry.Text?.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            StatusLabel.Text = "نام گروه نمی‌تواند خالی باشد.";
            return;
        }

        if (!HasValidSettings(_settings) || _editorGroupId is null)
        {
            StatusLabel.Text = "تنظیمات اتصال به هاب و نشست دستگاه لازم است.";
            return;
        }

        EditorSaveButton.IsEnabled = false;
        try
        {
            if (_editorMode == GroupEditorMode.Rename)
            {
                await Source.RenameGroupAsync(_editorGroupId, name);
                StatusLabel.Text = $"نام گروه به «{name}» تغییر کرد.";
            }
            else if (_editorMode == GroupEditorMode.AddSubgroup)
            {
                var parent = _groups.FirstOrDefault(group =>
                    string.Equals(group.GroupId, _editorGroupId, StringComparison.Ordinal));
                await Source.CreateGroupAsync(name, _editorGroupId, parent?.LeafName);
                StatusLabel.Text = $"زیرگروه «{name}» ساخته شد.";
            }

            CloseEditor();
            await LoadGroupsAsync();
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            StorePageDiagnostics.RecordPageError(nameof(ProductGroupsPage), exception, _settings);
            StatusLabel.Text = DescribeFailure(exception);
            EditorSaveButton.IsEnabled = true;
            return;
        }

        EditorSaveButton.IsEnabled = true;
    }

    private async void OnCreateGroupClicked(object? sender, EventArgs e)
    {
        var name = CreateGroupNameEntry.Text?.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            StatusLabel.Text = "نام گروه نمی‌تواند خالی باشد.";
            return;
        }

        if (!HasValidSettings(_settings))
        {
            StatusLabel.Text = "تنظیمات اتصال به هاب و نشست دستگاه لازم است.";
            return;
        }

        CreateGroupButton.IsEnabled = false;
        try
        {
            await Source.CreateGroupAsync(name);
            CreateGroupNameEntry.Text = string.Empty;
            StatusLabel.Text = $"گروه «{name}» ساخته شد.";
            await LoadGroupsAsync();
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            StorePageDiagnostics.RecordPageError(nameof(ProductGroupsPage), exception, _settings);
            StatusLabel.Text = DescribeFailure(exception);
        }
        finally
        {
            CreateGroupButton.IsEnabled = true;
        }
    }

    private async Task ConfirmDeleteAsync(GroupOption group, int affectedProducts, bool isSubgroup)
    {
        if (!HasValidSettings(_settings))
        {
            StatusLabel.Text = "تنظیمات اتصال به هاب و نشست دستگاه لازم است.";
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
            var outcome = await Source.DeleteGroupAsync(group.GroupId);
            StatusLabel.Text = FormattableString.Invariant(
                $"«{group.LeafName}» حذف شد؛ {outcome.AffectedProducts} کالا جابه‌جا شد.");
            await LoadGroupsAsync();
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            StorePageDiagnostics.RecordPageError(nameof(ProductGroupsPage), exception, _settings);
            StatusLabel.Text = DescribeFailure(exception);
        }
    }

    /// <summary>
    /// The Hub's own words decide the message: a duplicate at the same level, a missing level
    /// permission, or a network problem each read differently and none of them guess.
    /// </summary>
    private static string DescribeFailure(Exception exception)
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

    // Same measured theme pairs as the products table (light Ink/MutedInk on White = 16.34:1 /
    // 8.92:1; dark DarkText/DarkMuted on DarkCard #2A221C = 13.22:1 / 6.98:1).
    private static Color RowInk =>
        KandooTheme.Current() == AppTheme.Dark ? Color.FromArgb("#F4EBDD") : StoreSidebarHelper.Ink;

    private static Color RowMuted =>
        KandooTheme.Current() == AppTheme.Dark ? Color.FromArgb("#B9AC93") : StoreSidebarHelper.MutedInk;

    private static bool HasValidSettings(HubConnectionSettings? settings) =>
        settings is not null &&
        !string.IsNullOrWhiteSpace(settings.BaseUrl) &&
        settings.StoreId != Guid.Empty &&
        !string.IsNullOrWhiteSpace(settings.SessionToken);

    private static bool IsExpected(Exception exception) => exception is ArgumentException or
        FormatException or HttpRequestException or JsonException or InvalidOperationException or
        TaskCanceledException or CryptographicException;
}
