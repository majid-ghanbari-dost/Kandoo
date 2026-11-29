namespace Kandoo.App;

public partial class CrashReportPage : ContentPage
{
    private readonly HubConnectionSettings? _settings;
    private string _report = string.Empty;

    public CrashReportPage(HubConnectionSettings? settings = null)
    {
        _settings = HubConnectionResolver.Resolve(settings) ?? settings;
        InitializeComponent();
        StoreSidebarHelper.ApplyRoundedCorners(ReportCard, 12);
        LoadReport();
    }

    private void LoadReport()
    {
        try
        {
            LogsDirectoryLabel.Text = $"Logs: {AppCrashReports.Store.LogsDirectory}";
            _report = AppCrashReports.LoadSummaryBundle(_settings);
        }
        catch (Exception exception)
        {
            _report = string.Empty;
            CopyStatusLabel.Text = $"خواندن گزارش ممکن نشد: {exception.Message}";
        }

        ReportEditor.Text = string.IsNullOrWhiteSpace(_report)
            ? "گزارشی ثبت نشده است."
            : _report;
        CopyButton.IsEnabled = !string.IsNullOrWhiteSpace(_report);
    }

    private async void OnBackClicked(object? sender, EventArgs e)
    {
        if (Navigation.ModalStack.Count > 0)
        {
            await Navigation.PopModalAsync();
            return;
        }

        if (Navigation.NavigationStack.Count > 1)
        {
            await Navigation.PopAsync();
        }
    }

    private async void OnCopyClicked(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_report))
        {
            return;
        }

        try
        {
            await Clipboard.Default.SetTextAsync(_report);
            CopyStatusLabel.Text = "گزارش تشخیصی در حافظه موقت کپی شد.";
        }
        catch (Exception exception)
        {
            CopyStatusLabel.Text = $"کپی ممکن نشد: {exception.Message}";
        }
    }
}
