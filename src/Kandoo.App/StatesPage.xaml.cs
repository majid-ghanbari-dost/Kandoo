namespace Kandoo.App;

public sealed partial class StatesPage : ContentPage
{
    private readonly HttpClient _httpClient = new() { Timeout = TimeSpan.FromSeconds(5) };
    private HubConnectionSettings? _settings;

    public StatesPage(HubConnectionSettings? settings = null)
    {
        _settings = HubConnectionResolver.Resolve(settings) ?? settings;
        InitializeComponent();
        StoreSidebarHelper.AttachSidebar(
            this,
            SidebarHost,
            StoreSidebarSection.Review,
            () => _settings);

        StoreSidebarHelper.ApplyRoundedCorners(EmptyCard, 12);
        StoreSidebarHelper.ApplyRoundedCorners(HubDownCard, 12);
        StoreSidebarHelper.ApplyRoundedCorners(CrashErrorCard, 12);
    }

    private async void OnRetryClicked(object? sender, EventArgs e)
    {
        _settings = HubConnectionResolver.Resolve(_settings) ?? _settings;
        var baseUrl = _settings?.BaseUrl ?? HubConnectionResolver.LoadHubBaseUrl();
        if (string.IsNullOrWhiteSpace(baseUrl) ||
            !Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri))
        {
            ShowProbeStatus("نشانی سرویس کندو هنوز تنظیم نشده است؛ ابتدا راه‌اندازی یا جفت‌سازی را انجام دهید.", isError: true);
            return;
        }

        RetryButton.IsEnabled = false;
        RetryButton.Text = "در حال بررسی...";
        try
        {
            var healthUrl = $"{uri.AbsoluteUri.TrimEnd('/')}/health";
            using var response = await _httpClient.GetAsync(healthUrl);
            if (response.IsSuccessStatusCode)
            {
                ShowProbeStatus("ارتباط با سرویس کندو برقرار است.", isError: false);
            }
            else
            {
                ShowProbeStatus("سرویس کندو پاسخ درستی نداد.", isError: true);
            }
        }
        catch (Exception exception)
        {
            _ = StorePageDiagnostics.RecordPageError(nameof(StatesPage), exception, _settings);
            ShowProbeStatus("ارتباط با سرویس کندو هنوز برقرار نشد.", isError: true);
        }
        finally
        {
            RetryButton.Text = "تلاش دوباره";
            RetryButton.IsEnabled = true;
        }
    }

    private async void OnCopyReportClicked(object? sender, EventArgs e)
    {
        try
        {
            var lastCrash = AppCrashReports.Store.LoadLastReport();
            var payload = StorePageDiagnostics.Default.BuildSummaryBundle(
                lastCrash,
                hubBaseUrl: _settings?.BaseUrl,
                storeId: _settings?.StoreId);

            await Clipboard.Default.SetTextAsync(payload);
            CopyReportButton.Text = "کپی گزارش خطا ✓";
            ShowProbeStatus(
                string.IsNullOrWhiteSpace(lastCrash)
                    ? "خلاصهٔ وضعیت در حافظه موقت کپی شد."
                    : "گزارش تشخیصی و آخرین خطای برنامه در حافظه موقت کپی شد.",
                isError: false);
        }
        catch (Exception exception)
        {
            ShowProbeStatus("کپی گزارش انجام نشد.", isError: true);
        }
    }

    private void ShowProbeStatus(string message, bool isError)
    {
        ProbeStatusLabel.IsVisible = true;
        ProbeStatusLabel.Text = message;
        ProbeStatusLabel.TextColor = isError ? StoreSidebarHelper.Review : StoreSidebarHelper.Green;
    }
}
