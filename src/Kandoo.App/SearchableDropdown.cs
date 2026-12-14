using Kandoo.App.Logic;
using Microsoft.Maui.Controls.Shapes;

namespace Kandoo.App;

/// <summary>
/// PO-10: a dropdown field with type-ahead. Clicking or tapping the field (or its arrow) opens a
/// scrollable list of every choice; typing narrows it («تش» suggests «تشریفات»); a click on a
/// choice (or Enter on the typed text) selects it. The group and the subgroup are two independent
/// instances. Every colour is a light/dark pair, so it reads in both themes.
/// Every choice is listed (there is no row cap): the list is a fixed-height ScrollView, so the last
/// choice of a long list is reached by scrolling.
/// </summary>
internal sealed class SearchableDropdown : ContentView
{
    private const double RowHeight = 40;
    private const double MaxListHeight = 200;

    private static readonly Color Ink = Color.FromArgb("#2B1D0E");
    private static readonly Color DarkText = Color.FromArgb("#F4EBDD");
    private static readonly Color LightField = Color.FromArgb("#FFFFFF");
    private static readonly Color DarkField = Color.FromArgb("#322820");
    private static readonly Color LightBorder = Color.FromArgb("#C9B88E");
    private static readonly Color DarkBorder = Color.FromArgb("#8C7A68");
    private static readonly Color LightMuted = Color.FromArgb("#5A4630");
    private static readonly Color DarkMuted = Color.FromArgb("#B9AC93");
    private static readonly Color LightCard = Color.FromArgb("#FFFFFF");
    private static readonly Color DarkCard = Color.FromArgb("#2A221C");
    private static readonly Color LightWax = Color.FromArgb("#F5E9C8");
    private static readonly Color DarkWax = Color.FromArgb("#3D3225");
    private static readonly Color LightSelected = Color.FromArgb("#FFF3D0");
    private static readonly Color DarkSelected = Color.FromArgb("#3D3225");

    private readonly Entry _entry;
    private readonly Button _toggle;
    private readonly Border _listBorder;
    private readonly ScrollView _listScroll;
    private readonly VerticalStackLayout _listStack;
    private IReadOnlyList<DropdownItem> _items = Array.Empty<DropdownItem>();
    private DropdownItem? _selected;
    private bool _suppressTextChanged;

    public SearchableDropdown()
    {
        _entry = new Entry
        {
            FontFamily = "Vazirmatn",
            FontSize = 15,
            MinimumHeightRequest = 44,
            BackgroundColor = Colors.Transparent,
            ReturnType = ReturnType.Done
        };
        _entry.SetAppThemeColor(Entry.TextColorProperty, Ink, DarkText);
        _entry.SetAppThemeColor(Entry.PlaceholderColorProperty, LightMuted, DarkMuted);

        var entryBorder = new Border
        {
            StrokeThickness = 1,
            Padding = new Thickness(8, 0),
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(8) },
            Content = _entry
        };
        entryBorder.SetAppThemeColor(VisualElement.BackgroundColorProperty, LightField, DarkField);
        entryBorder.SetAppTheme<Brush>(Border.StrokeProperty, new SolidColorBrush(LightBorder), new SolidColorBrush(DarkBorder));

        _toggle = new Button
        {
            Text = "▾",
            FontSize = 16,
            WidthRequest = 44,
            HeightRequest = 44,
            Padding = new Thickness(0),
            CornerRadius = 8
        };
        _toggle.SetAppThemeColor(VisualElement.BackgroundColorProperty, LightWax, DarkWax);
        _toggle.SetAppThemeColor(Button.TextColorProperty, Ink, DarkText);
        SemanticProperties.SetDescription(_toggle, "نمایش فهرست گزینه‌ها");

        _listStack = new VerticalStackLayout { Spacing = 0 };
        _listScroll = new ScrollView { Content = _listStack };
        _listBorder = new Border
        {
            IsVisible = false,
            StrokeThickness = 1,
            Padding = new Thickness(0),
            Margin = new Thickness(0, 4, 0, 0),
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(8) },
            Content = _listScroll
        };
        _listBorder.SetAppThemeColor(VisualElement.BackgroundColorProperty, LightCard, DarkCard);
        _listBorder.SetAppTheme<Brush>(Border.StrokeProperty, new SolidColorBrush(LightBorder), new SolidColorBrush(DarkBorder));

        var row = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto)
            },
            ColumnSpacing = 8
        };
        row.Add(entryBorder, 0, 0);
        row.Add(_toggle, 1, 0);

        var root = new VerticalStackLayout { Spacing = 0 };
        root.Add(row);
        root.Add(_listBorder);
        Content = root;

        _entry.Focused += (_, _) => OpenList(showAll: _selected is not null && string.Equals(_entry.Text, _selected.Text, StringComparison.Ordinal));
        _entry.TextChanged += OnEntryTextChanged;
        _entry.Completed += (_, _) => AcceptTypedText();
        _toggle.Clicked += (_, _) =>
        {
            if (_listBorder.IsVisible)
            {
                CloseList();
            }
            else
            {
                OpenList(showAll: true);
            }
        };
    }

    /// <summary>Raised when the operator picks a choice, or clears the field (null).</summary>
    public event EventHandler<DropdownItem?>? SelectionChanged;

    public string Placeholder
    {
        get => _entry.Placeholder ?? string.Empty;
        set => _entry.Placeholder = value;
    }

    public string AccessibleName
    {
        set => SemanticProperties.SetDescription(_entry, value);
    }

    public DropdownItem? Selected => _selected;

    public bool IsListOpen => _listBorder.IsVisible;

    /// <summary>How many rows the list currently holds (every matching choice, uncapped).</summary>
    public int VisibleRowCount => _listStack.Children.OfType<Button>().Count();

    /// <summary>The height of the scrolling list: at most <see cref="MaxListHeight"/>, so a long list scrolls.</summary>
    public double ListHeight => _listScroll.HeightRequest;

    /// <summary>Replaces the choices and the current selection without raising <see cref="SelectionChanged"/>.</summary>
    public void SetItems(IReadOnlyList<DropdownItem> items, string? selectedId)
    {
        ArgumentNullException.ThrowIfNull(items);
        _items = items;
        _selected = selectedId is null
            ? null
            : items.FirstOrDefault(item => string.Equals(item.Id, selectedId, StringComparison.Ordinal));
        SetText(_selected?.Text ?? string.Empty);
        CloseList();
        RebuildList(null);
    }

    private void OnEntryTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (_suppressTextChanged)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(e.NewTextValue))
        {
            if (_selected is not null)
            {
                _selected = null;
                SelectionChanged?.Invoke(this, null);
            }

            RebuildList(null);
        }
        else
        {
            // A non-empty edit is a new, uncommitted query. Drop the previous choice immediately
            // so the owner clears dependent subgroup/actions instead of acting on a stale group.
            if (_selected is not null)
            {
                _selected = null;
                SelectionChanged?.Invoke(this, null);
            }

            RebuildList(e.NewTextValue);
        }

        _listBorder.IsVisible = true;
    }

    private void OpenList(bool showAll)
    {
        RebuildList(showAll ? null : _entry.Text);
        _listBorder.IsVisible = true;
    }

    private void CloseList() => _listBorder.IsVisible = false;

    private void AcceptTypedText()
    {
        var matches = DropdownFilter.Filter(_items, _entry.Text);
        if (matches.Count > 0)
        {
            Select(matches[0]);
        }
    }

    private void Select(DropdownItem item)
    {
        _selected = item;
        SetText(item.Text);
        CloseList();
        SelectionChanged?.Invoke(this, item);
    }

    private void SetText(string text)
    {
        _suppressTextChanged = true;
        try
        {
            _entry.Text = text;
        }
        finally
        {
            _suppressTextChanged = false;
        }
    }

    private void RebuildList(string? query)
    {
        var matches = DropdownFilter.Filter(_items, query);
        _listStack.Children.Clear();
        if (matches.Count == 0)
        {
            var empty = new Label
            {
                Text = "موردی یافت نشد",
                FontFamily = "Vazirmatn",
                FontSize = 14,
                Padding = new Thickness(12, 10)
            };
            empty.SetAppThemeColor(Label.TextColorProperty, LightMuted, DarkMuted);
            _listStack.Add(empty);
            _listScroll.HeightRequest = RowHeight;
            return;
        }

        foreach (var match in matches)
        {
            _listStack.Add(BuildRow(match));
        }

        _listScroll.HeightRequest = Math.Min(MaxListHeight, matches.Count * RowHeight);
    }

    private Button BuildRow(DropdownItem item)
    {
        var isSelected = _selected is not null && string.Equals(_selected.Id, item.Id, StringComparison.Ordinal);
        var button = new Button
        {
            Text = item.Text,
            FontFamily = isSelected ? "Vazirmatn-Bold" : "Vazirmatn",
            FontSize = 14,
            HeightRequest = RowHeight,
            Padding = new Thickness(12, 0),
            CornerRadius = 0,
            BorderWidth = 0,
            HorizontalOptions = LayoutOptions.Fill
        };
        button.SetAppThemeColor(Button.TextColorProperty, Ink, DarkText);
        if (isSelected)
        {
            button.SetAppThemeColor(VisualElement.BackgroundColorProperty, LightSelected, DarkSelected);
        }
        else
        {
            button.BackgroundColor = Colors.Transparent;
        }

        SemanticProperties.SetDescription(button, item.Text);
        button.Clicked += (_, _) => Select(item);
        return button;
    }
}
