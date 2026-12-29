#if ANDROID
using System.Net.Http;

namespace Kandoo.App;

/// <summary>
/// PO 2026-12-28 (screens 14-16): a paired phone must not ask for a pairing code again. The
/// old QR form on the home page is replaced by the connection state and one explicit action
/// to pair again. PO 2026-12-29: the state also says whether the store computer answers now.
/// </summary>
public partial class MainPage
{
    private bool _phoneConnectionShown;

    protected override void OnHandlerChanged()
    {
        base.OnHandlerChanged();
        if (_phoneConnectionShown || PairingSection.Parent is not Layout host)
        {
            return;
        }

        _phoneConnectionShown = true;
        PairingSection.IsVisible = false;
        if (_profile.Role is not (AppUserRole.Store or AppUserRole.Both))
        {
            return;
        }

        bool paired = new PhonePairingStore(FileSystem.AppDataDirectory).Load() is not null;
        var state = new Label
        {
            Text = paired ? "این گوشی به فروشگاه جفت شده است." : "این گوشی هنوز به فروشگاه متصل نیست.",
            HorizontalTextAlignment = TextAlignment.Start
        };
        var pairAgain = new Button
        {
            Text = paired ? "اتصال دوباره به فروشگاه" : "اتصال به فروشگاه",
            HorizontalOptions = LayoutOptions.Start
        };
        pairAgain.Clicked += async (_, _) => await Navigation.PushAsync(new PhonePairPage(_profiles));
        host.Children.Add(state);
        host.Children.Add(pairAgain);

        if (paired)
        {
            Appearing += async (_, _) => await ShowReachabilityAsync(state);
            _ = ShowReachabilityAsync(state);
        }
    }

    private static async Task ShowReachabilityAsync(Label state)
    {
        var settings = HubConnectionResolver.Resolve();
        if (settings is null)
        {
            return;
        }

        state.Text = "در حال بررسی اتصال…";
        bool reachable;
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(4) };
            using var response = await http.GetAsync(settings.BaseUrl.TrimEnd('/') + "/health");
            reachable = response.IsSuccessStatusCode;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or InvalidOperationException or UriFormatException)
        {
            reachable = false;
        }

        state.Text = reachable
            ? "کامپیوتر فروشگاه در دسترس است."
            : "کامپیوتر فروشگاه در دسترس نیست. شبکه و باز بودن برنامهٔ ویندوز را بررسی کنید.";
    }
}
#endif
