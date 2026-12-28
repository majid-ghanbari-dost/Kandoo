using System.Net.Http;

namespace Kandoo.App;

public partial class PhonePairPage : ContentPage
{
    private readonly IUserProfileStore _profiles;
    private readonly IPhonePairingStore _pairingStore;
    private readonly PhonePairingFlow _flow;
    private bool _busy;

    public PhonePairPage(IUserProfileStore profiles)
    {
        _profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
        InitializeComponent();
        KandooTopBar.Attach(this);
        _pairingStore = new PhonePairingStore(FileSystem.AppDataDirectory);
        var http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        _flow = new PhonePairingFlow(
            new LocalPhonePairingTransport(
                new LanHubDisplayCodeGrantResolver(http),
                _ => new HubPairingDataSource(http)),
            _pairingStore);
    }

    private async void OnPairClicked(object? sender, EventArgs e)
    {
        if (_busy) return;
        _busy = true;
        PairButton.IsEnabled = false;
        StatusLabel.IsVisible = true;
        StatusLabel.Text = "در حال اتصال…";
        try
        {
            // A Persian keyboard types Persian digits; the Hub compares Latin ones.
            await _flow.PairAsync(HubConnectionResolver.NormalizeAsciiDigits(PairingCodeEntry.Text));
            var profile = _profiles.Load() ?? new LocalUserProfile(AppUserRole.Store);
            Application.Current!.MainPage = KandooNavigation.Create(RoleStartPages.HomeFor(profile, _profiles));
        }
        catch (PhonePairingException ex)
        {
            StatusLabel.Text = ex.Message;
        }
        catch (Exception)
        {
            StatusLabel.Text = "اتصال انجام نشد. کد را بررسی کنید و دوباره تلاش کنید.";
        }
        finally
        {
            _busy = false;
            PairButton.IsEnabled = true;
        }
    }
}
