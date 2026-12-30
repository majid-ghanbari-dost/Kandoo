using Microsoft.Maui.LifecycleEvents;

namespace Kandoo.App;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
#if WINDOWS
        WindowsStartupDiagnostics.Write("maui.create.begin");
#endif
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
                        WindowsStartupDiagnostics.Write("maui.window.created");
                        try
                        {
                        bool isSetup = false;
                        if (Application.Current?.MainPage is NavigationPage navigationPage)
                        {
                            isSetup = navigationPage.RootPage is SetupWizardPage;
                        }

                        Kandoo.App.WinUI.WindowChrome.Configure(window, isSetup);
                        WindowsStartupDiagnostics.Write("maui.window.chrome.configured");
                        }
                        catch (Exception exception)
                        {
                            WindowsStartupDiagnostics.Write("maui.window.chrome.failed", exception);
                            throw;
                        }
                    });
                });
#endif
            })
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("Vazirmatn-Regular.ttf", "Vazirmatn");
                fonts.AddFont("Vazirmatn-Bold.ttf", "Vazirmatn-Bold");
            })
#if WINDOWS
            // PM 2026-12-05 finding (extra NavigationPage bar): the NavigationPage's platform
            // WinUI NavigationView renders its own header pane (chevron + duplicate page title)
            // stacked above the shared KandooTopBar. KandooTopBar is the app's real bar, so the
            // platform header pane is collapsed. The NavigationPage still owns the stack, so
            // Back, rail navigation and page pushes are unaffected.
            .ConfigureMauiHandlers(handlers =>
            {
                handlers.AddHandler<NavigationPage, Kandoo.App.WinUI.HeaderlessNavigationViewHandler>();
            })
#endif
            ;
#if ANDROID
        // PO 2026-12-18 (first Android test, screens 0 and 1): the native Android edit box draws
        // its own underline and inner padding inside the bordered field, so typed text was cut in
        // half and a second line showed under it. The field's Border is the only frame: remove the
        // native background and padding from every Entry.
        Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping("KandooFlatEntry", (handler, view) =>
        {
            handler.PlatformView.Background = null;
            handler.PlatformView.SetPadding(0, 0, 0, 0);
        });
        // PO 2026-12-30 (screens 29-30): radio buttons were painted with a solid box in the
        // opposite theme's colour, which made their captions unreadable. They have no box.
        Microsoft.Maui.Handlers.RadioButtonHandler.Mapper.AppendToMapping("KandooClearRadio", (handler, view) =>
        {
            if (view is RadioButton radio && radio.BackgroundColor is null)
            {
                radio.BackgroundColor = Colors.Transparent;
            }
        });
#endif
        var app = builder.Build();
#if WINDOWS
        WindowsStartupDiagnostics.Write("maui.create.completed");
#endif
        return app;
    }
}
