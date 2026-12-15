using System.Text.Json;

namespace Kandoo.App;

public partial class InvoicesListPage : ContentPage
{
    private readonly HttpClient _httpClient = new();
    private HubConnectionSettings? _settings;
    private string? _lastError;
    private string? _nextCursor;

    public InvoicesListPage(HubConnectionSettings? settings = null)
    {
        _settings = settings;
        InitializeComponent();
        StoreSidebarHelper.AttachSidebar(
            this,
            SidebarHost,
            StoreSidebarSection.Invoices,
            () => _settings);
        StoreSidebarHelper.ApplyRoundedCorners(EmptyState, 12);
        LoadButton.IsEnabled = _settings is not null;
        StatusLabel.Text = _settings is null
            ? "تنظیمات هاب فراهم نشده است."
            : "آماده بارگذاری فاکتورها.";
    }

    private async void OnLoadClicked(object? sender, EventArgs e) => await LoadAsync(false);

    private async void OnMoreClicked(object? sender, EventArgs e) => await LoadAsync(true);

    private async Task LoadAsync(bool append)
    {
        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        if (_settings is null)
        {
            StatusLabel.Text = "سرویس کندو در دسترس نیست؛ دوباره تلاش کنید.";
            return;
        }
        if (append && string.IsNullOrEmpty(_nextCursor)) return;
        LoadButton.IsEnabled = false;
        MoreButton.IsEnabled = false;
        _lastError = null;
        try
        {
            var page = await new HubInvoicesListDataSource(_httpClient, _settings)
                .LoadAsync(append ? _nextCursor : null);
            if (!append) InvoicesList.Clear();
            foreach (var row in page.Items)
            {
                var parts = new List<string> { row.Number };
                if (!string.IsNullOrEmpty(row.CustomerMarker)) parts.Add(row.CustomerMarker);
                if (row.SmsLabel is not null) parts.Add(row.SmsLabel);
                InvoicesList.Add(new Label { Text = string.Join(" • ", parts), Style = KandooStyles.Find(this, "BodyStyle") });
            }
            _nextCursor = page.NextCursor;
            MoreButton.IsVisible = !string.IsNullOrEmpty(_nextCursor);
            EmptyState.IsVisible = InvoicesList.Count == 0;
            StatusLabel.Text = EmptyState.IsVisible ? "" : "فاکتورها بارگذاری شدند.";
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            _lastError = exception.Message;
            StatusLabel.Text = "بارگذاری فاکتورها انجام نشد؛ دوباره تلاش کنید.";
        }
        finally
        {
            LoadButton.IsEnabled = true;
            MoreButton.IsEnabled = true;
        }
    }

    private static bool IsExpected(Exception exception) => exception is ArgumentException or
        FormatException or HttpRequestException or JsonException or InvalidOperationException or
        TaskCanceledException;
}
