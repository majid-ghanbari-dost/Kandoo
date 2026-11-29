namespace Kandoo.App;

public partial class CrashReportPage : ContentPage
{
    private string _report = string.Empty;

    public CrashReportPage()
    {
        InitializeComponent();
        LoadReport();
        ShowLogFolder();
    }

    /// <summary>
    /// Item 5 asks for a log folder, not just a copy button. The path is shown verbatim so a
    /// user can read it over the phone to support, and the button opens it in the file manager.
    /// </summary>
    private void ShowLogFolder()
    {
        try
        {
            LogFolderLabel.Text = AppCrashReports.LogDirectory;
        }
        catch (Exception exception)
        {
            LogFolderLabel.Text = "—";
            LogFolderStatusLabel.Text = $"مسیر پوشه گزارش‌ها خوانده نشد: {exception.Message}";
            OpenLogFolderButton.IsEnabled = false;
        }
    }

    private async void OnOpenLogFolderClicked(object? sender, EventArgs e)
    {
        try
        {
            var folder = AppCrashReports.LogDirectory;
            // A missing folder is normal before the first event; create it so the button is
            // never a dead end that silently does nothing.
            Directory.CreateDirectory(folder);

            // Opening a *folder* is only meaningful where a file manager exists. On Windows a
            // file:// URI through Launcher is unreliable, so start Explorer directly; on Android
            // the app sandbox has no browsable folder, so the path is shown for copying instead
            // of opening a URI that no activity handles.
#if WINDOWS
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = folder,
                UseShellExecute = true
            });
            LogFolderStatusLabel.Text = "پوشه گزارش‌ها باز شد.";
#else
            await Task.CompletedTask;
            LogFolderStatusLabel.Text = "مسیر بالا را کپی کنید؛ پوشه گزارش‌ها داخل فضای برنامه است.";
#endif
        }
        catch (Exception exception)
        {
            LogFolderStatusLabel.Text =
                $"باز کردن پوشه ممکن نشد؛ مسیر را دستی باز کنید: {exception.Message}";
        }
    }

    private void LoadReport()
    {
        try
        {
            _report = AppCrashReports.Store.LoadLastReport();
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

    private async void OnBackClicked(object? sender, EventArgs e) =>
        await Navigation.PopModalAsync();

    private async void OnCopyClicked(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_report))
        {
            return;
        }

        try
        {
            await Clipboard.Default.SetTextAsync(_report);
            CopyStatusLabel.Text = "گزارش کپی شد.";
        }
        catch (Exception exception)
        {
            CopyStatusLabel.Text = $"کپی ممکن نشد: {exception.Message}";
        }
    }
}
