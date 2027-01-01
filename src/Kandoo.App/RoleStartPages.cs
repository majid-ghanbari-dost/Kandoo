namespace Kandoo.App;

/// <summary>
/// MAUI-side factory for the role-switch routing (C-92). The decision lives in
/// <see cref="RoleStart"/> (unit-tested); this class only materializes the pages.
/// Used by App start-up and by RoleSelectionPage.Select (the «نقش‌ها» switch).
/// </summary>
public static class RoleStartPages
{
    public static Page HomeFor(LocalUserProfile profile, IUserProfileStore profiles)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(profiles);
#if WINDOWS
        const bool isWindows = true;
#else
        const bool isWindows = false;
#endif
#if ANDROID
        PublishPhonePairing();
        KeepPhoneSessionAlive();
        if (!isWindows && (profile.Role is AppUserRole.Store or AppUserRole.Both) &&
            new PhonePairingStore(FileSystem.AppDataDirectory).Load() is null)
        {
            return new PhonePairPage(profiles);
        }
#endif
        return RoleStart.For(profile.Role, isWindows) switch
        {
            RoleStartKind.CustomerHome => new CustomerInvoicesPage(),
            _ => new MainPage(profile, profiles),
        };
    }

    public static NavigationPage Create(LocalUserProfile profile, IUserProfileStore profiles) =>
        KandooNavigation.Create(HomeFor(profile, profiles), "فاکتور دیجیتال کندو");

#if ANDROID
    private static bool _keepingSession;
    private static DateTimeOffset _lastRenewal = DateTimeOffset.MinValue;

    private static void PublishPhonePairing()
    {
        var pairing = new PhonePairingStore(FileSystem.AppDataDirectory).Load();
        if (pairing is null)
        {
            return;
        }

        try
        {
            PhonePairingBridge.Publish(pairing);
            ReviewModeStore.Save(real: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            System.Diagnostics.Debug.WriteLine($"Phone pairing publish skipped: {exception.Message}");
        }
    }

    private static void KeepPhoneSessionAlive()
    {
        if (_keepingSession || Application.Current is not { } app)
        {
            return;
        }

        _keepingSession = true;
        app.PageAppearing += async (_, _) => await RenewPhoneSessionAsync();
        var timer = app.Dispatcher.CreateTimer();
        timer.Interval = TimeSpan.FromMinutes(15);
        timer.Tick += async (_, _) => await RenewPhoneSessionAsync();
        timer.Start();
        app.Dispatcher.Dispatch(async () => await RenewPhoneSessionAsync());
    }

    private static async Task RenewPhoneSessionAsync()
    {
        if (DateTimeOffset.UtcNow - _lastRenewal < TimeSpan.FromMinutes(10))
        {
            return;
        }

        var previous = _lastRenewal;
        _lastRenewal = DateTimeOffset.UtcNow;
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(6) };
        if (!await PhoneSessionKeeper.RenewAsync(http, new PhonePairingStore(FileSystem.AppDataDirectory)))
        {
            // Try again at the next chance rather than ten minutes from now.
            _lastRenewal = previous;
        }
    }
#endif
}
