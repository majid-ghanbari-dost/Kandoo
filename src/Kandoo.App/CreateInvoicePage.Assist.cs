using System.Globalization;
using Kandoo.App.Logic;

namespace Kandoo.App;

/// <summary>
/// PO 2026-12-30 (screens 23-28 and 81-82), the invoice page: a chosen product is not lost when
/// «صدور» is pressed without «+»; an exact digit code fills every field; name, type and colour
/// narrow the list together; the phone gets «بازگشت» and the theme switch.
/// </summary>
public partial class CreateInvoicePage
{
    private const int SearchLimit = 50;
    private const int ShownResults = 12;
    private bool _assistAttached;

    protected override void OnParentSet()
    {
        base.OnParentSet();
        if (_assistAttached)
        {
            return;
        }

        _assistAttached = true;
        if (DeviceInfo.Platform == DevicePlatform.Android)
        {
            KandooTopBar.Attach(this);
        }

        ProductTypeEntry.IsReadOnly = false;
        ProductColorEntry.IsReadOnly = false;
        ProductTypeEntry.Placeholder = "نوع کالا";
        ProductColorEntry.Placeholder = "رنگ کالا";
        foreach (var entry in new[] { ProductTagEntry, ProductNameEntry, ProductTypeEntry, ProductColorEntry })
        {
            entry.TextChanged += OnAssistedSearchChanged;
        }

        // A selected product with a quantity is a line the store meant to add.
        IssueButton.Pressed += (_, _) =>
        {
            if (_selectedProduct is not null && ParseQuantity() > 0 && ParseUnitPrice() >= 0)
            {
                OnAddRowClicked(this, EventArgs.Empty);
            }
        };

        GiveProductGridItsRows(this);
#if WINDOWS
        PrintCheckbox.HandlerChanged += (_, _) =>
        {
            if (PrintCheckbox.Handler?.PlatformView is Microsoft.UI.Xaml.Controls.CheckBox box)
            {
                // WinUI reserves 120 units for a check box, which pushed its caption away.
                box.MinWidth = 0;
            }
        };
#endif
    }

    /// <summary>The product fields use two grid rows that the XAML never declared, so they overlapped.</summary>
    private static void GiveProductGridItsRows(IVisualTreeElement element)
    {
        if (element is Grid { ColumnDefinitions.Count: 3, RowDefinitions.Count: 0 } grid)
        {
            var rows = grid.Children.OfType<View>().Select(view => Grid.GetRow(view)).DefaultIfEmpty(0).Max();
            for (int row = 0; rows > 0 && row <= rows; row++)
            {
                grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            }
        }

        foreach (var child in element.GetVisualChildren())
        {
            GiveProductGridItsRows(child);
        }
    }

    private static string Wanted(string? text)
    {
        var value = (text ?? string.Empty).Trim();
        return value == "—" ? string.Empty : value;
    }

    private async void OnAssistedSearchChanged(object? sender, TextChangedEventArgs e)
    {
        if (_suppressSearch) return;

        if (_selectedProduct is not null)
        {
            // The fields no longer describe the chosen product.
            _selectedProduct = null;
            if (ReferenceEquals(sender, ProductTagEntry) || ReferenceEquals(sender, ProductNameEntry))
            {
                _suppressSearch = true;
                ProductTypeEntry.Text = string.Empty;
                ProductColorEntry.Text = string.Empty;
                UnitPriceEntry.Text = string.Empty;
                _suppressSearch = false;
            }
        }

        var code = HubConnectionResolver.NormalizeSearchDigits(Wanted(ProductTagEntry.Text));
        var byCode = ReferenceEquals(sender, ProductTagEntry) && code.Length > 0;
        var name = Wanted(ProductNameEntry.Text);
        var type = Wanted(ProductTypeEntry.Text);
        var color = Wanted(ProductColorEntry.Text);
        var query = byCode ? code : name.Length > 0 ? name : type.Length > 0 ? type : color;

        // This search replaces the plain one that the XAML handler just started.
        _searchCancellation?.Cancel();
        _searchCancellation?.Dispose();
        _searchCancellation = new CancellationTokenSource();
        var token = _searchCancellation.Token;

        if (query.Length == 0 || !HasValidSettings(_settings))
        {
            ClearSearchResults();
            return;
        }

        try
        {
            // A code gets a longer pause so that «9» is not taken while «96» is being typed.
            await Task.Delay(byCode ? 700 : 300, token);
            var source = new HubProductDataSource(_httpClient, _settings!);
            var rows = await source.LoadProductsAsync(
                null, HubConnectionResolver.NormalizeSearchDigits(query), SearchLimit, token);
            token.ThrowIfCancellationRequested();

            if (byCode)
            {
                var exact = rows.Where(row => row.ProductTagNumber is { } tag &&
                    HubConnectionResolver.NormalizeSearchDigits(tag.ToString(CultureInfo.InvariantCulture)) == code).ToList();
                if (exact.Count == 1)
                {
                    SelectProduct(exact[0]);
                    return;
                }
            }
            else
            {
                rows = rows.Where(row =>
                    Matches(row.Name, name) && Matches(row.Type, type) && Matches(row.Color, color)).ToList();
            }

            ShowChoices(rows);
        }
        catch (OperationCanceledException)
        {
            // superseded by the next keystroke
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _lastError = StorePageDiagnostics.RecordPageError(nameof(CreateInvoicePage), exception, _settings);
            CopyReportButton.IsVisible = true;
            ProductSearchStatusLabel.IsVisible = true;
            ProductSearchStatusLabel.Text = "جست‌وجوی کالا انجام نشد؛ دوباره تلاش کنید.";
        }
    }

    private static bool Matches(string? value, string wanted) =>
        wanted.Length == 0 || (value ?? string.Empty).Contains(wanted, StringComparison.CurrentCultureIgnoreCase);

    private void ShowChoices(IReadOnlyList<ProductRow> rows)
    {
        RenderSearchResults(rows.Take(ShownResults).ToList());
        var buttons = ProductResults.Children.OfType<Button>().ToList();
        for (int index = 0; index < buttons.Count && index < rows.Count; index++)
        {
            var row = rows[index];
            buttons[index].Text = string.Join(" · ", new[]
            {
                row.Name, row.Type, row.Color, row.TagDisplay.Replace("تگ", "کد", StringComparison.Ordinal), row.PriceDisplay
            }.Where(part => !string.IsNullOrWhiteSpace(part)));
        }

        if (rows.Count > ShownResults)
        {
            ProductSearchStatusLabel.Text = "کالاهای زیادی پیدا شد؛ نوع یا رنگ را هم بنویسید.";
        }
    }
}
