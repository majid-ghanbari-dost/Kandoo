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
                // DEF-01/DEF-02 (round 8): apply the window chrome (icon, clamp to the monitor
                // work area, centered, OS-standard caption buttons) to the WinUI window as soon
                // as MAUI creates it. The Setup wizard gets 880 x 720; the main window gets
                // 1280 x 800; both are re-placed on every launch and on the setup -> main swap.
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
