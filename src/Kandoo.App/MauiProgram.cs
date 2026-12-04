using Microsoft.Maui.LifecycleEvents;

namespace Kandoo.App;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        AppCrashReports.RegisterGlobalHandlers();
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureLifecycleEvents(lifecycle =>
            {
#if WINDOWS
                // C-DESIGN: apply UI-QUALITY-SPEC §1 chrome (ink title bar, cream text) to the
                // WinUI window as soon as it is created by MAUI. The Setup wizard gets a fixed,
                // centered 760 x 820 window; the main window defaults to 1280 x 800.
                lifecycle.AddWindows(windows =>
                {
                    windows.OnWindowCreated(window =>
                    {
                        bool isSetup = false;
                        if (Application.Current?.MainPage is NavigationPage navigationPage)
                        {
                            isSetup = navigationPage.RootPage is SetupWizardPage;
                        }

                        Kandoo.App.WinUI.WindowChrome.Configure(window, isSetup);
                    });
                });
#endif
            })
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("Vazirmatn-Regular.ttf", "Vazirmatn");
                fonts.AddFont("Vazirmatn-Bold.ttf", "Vazirmatn-Bold");
            });
        return builder.Build();
    }
}
