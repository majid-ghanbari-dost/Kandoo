using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;

namespace Kandoo.App.Logic;

/// <summary>
/// Keeps Hub requests working across a session expiry: on <c>401</c> it renews the owner session once
/// and retries the request with the new token.
/// </summary>
/// <remarks>
/// DEF-10 (M-025 item 1): the Hub session lasts one hour (<c>Program.cs</c> <c>now.AddHours(1)</c>) and
/// the owner's build made every Products request answer 401 after that hour, which the page rendered as
/// an empty list. The renewal machinery (<see cref="HubSessionGuard"/>) is only useful if the requests
/// actually go through it, so it is a handler on the ONE Hub client the pages share
/// (<c>StoreSidebarHelper.CreateHubHttpClient</c>) rather than a call each page must remember.
///
/// Two behaviours matter and are both tested:
/// <list type="bullet">
/// <item>renewal happens only for 401 — a 403/409 is a refusal, not an expiry, and must not be retried;</item>
/// <item>the retry uses the NEW token, and later requests do too, so a page does not have to be reloaded.</item>
/// </list>
///
/// The bearer header is always taken from the current token record when one exists. That is what makes
/// the new token effective for every later request even though the data sources captured their settings
/// object at construction time.
/// </remarks>
public sealed class HubSessionRenewalHandler : DelegatingHandler
{
    private readonly Func<DeviceTokenRecord?> _currentToken;
    private readonly Func<HubConnectionSettings?> _settings;
    private readonly Func<HubConnectionSettings, string?> _renew;
    private readonly Func<HttpClient> _newClient;

    /// <summary>Production wiring: the shared token file, the resolved settings, and real HTTP.</summary>
    public HubSessionRenewalHandler()
        : this(
            () => new SharedTokenFile().Load(),
            () => HubConnectionResolver.Resolve(),
            settings => HubSessionGuard.TryRenew(settings),
            () => new HttpClient { Timeout = TimeSpan.FromSeconds(30) },
            new HttpClientHandler())
    {
    }

    /// <summary>Test wiring: every dependency is supplied, so no file and no real network is touched.</summary>
    /// <param name="innerHandler">
    /// The transport this handler sends through. Required: a <see cref="DelegatingHandler"/> with a null
    /// InnerHandler throws on the first request, and a test that never sends would not notice.
    /// </param>
    public HubSessionRenewalHandler(
        Func<DeviceTokenRecord?> currentToken,
        Func<HubConnectionSettings?> settings,
        Func<HubConnectionSettings, string?> renew,
        Func<HttpClient> newClient,
        HttpMessageHandler innerHandler)
    {
        _currentToken = currentToken ?? throw new ArgumentNullException(nameof(currentToken));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _renew = renew ?? throw new ArgumentNullException(nameof(renew));
        _newClient = newClient ?? throw new ArgumentNullException(nameof(newClient));
        InnerHandler = innerHandler ?? throw new ArgumentNullException(nameof(innerHandler));
    }

    /// <summary>
    /// Where a renewal is recorded (the app sets this to its diagnostics log). Null in tests and in any
    /// host that has no logger; renewal never depends on logging succeeding.
    /// </summary>
    public static Action<string>? NoteSink { get; set; }

    /// <summary>How many renewals this handler performed; read by the diagnostics report.</summary>
    public int Renewals { get; private set; }

    /// <summary>True when the last renewal attempt was refused by the Hub (not merely unreachable).</summary>
    public bool LastRenewalRefused { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Use the newest token, not the one the caller captured when the page was built.
        var current = _currentToken()?.Token;
        if (!string.IsNullOrWhiteSpace(current))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", current);
        }

        var response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode != HttpStatusCode.Unauthorized)
        {
            return response;
        }

        var settings = _settings();
        if (settings is null)
        {
            return response;
        }

        var renewed = _renew(settings);
        if (string.IsNullOrWhiteSpace(renewed))
        {
            // Renewal was refused or impossible: the caller gets the original 401 and shows the
            // store-facing message. Nothing is retried with a token that cannot work.
            LastRenewalRefused = true;
            return response;
        }

        Renewals++;
        LastRenewalRefused = false;
        // DEF-10 observability: the owner's report could only say "the groups disappeared". The note is
        // written through a sink the APP installs (AppCrashReports.LogNote), because this file also
        // compiles into the test project, which does not contain the app-only logger. Technical detail
        // only; it never reaches a store-facing string (M-025 item 4).
        NoteSink?.Invoke(FormattableString.Invariant(
            $"HubSession session renewed after HTTP 401; renewal #{Renewals} for store {settings.StoreId:D}"));
        response.Dispose();

        using var retry = await CloneAsync(request, cancellationToken).ConfigureAwait(false);
        retry.Headers.Authorization = new AuthenticationHeaderValue("Bearer", renewed);
        // A fresh client: the handler's own inner handler may be the one that refused the token.
        // It must NOT be disposed here: the returned response still reads from its connection.
        var client = _newClient();
        var retried = await client.SendAsync(retry, cancellationToken).ConfigureAwait(false);
        return new ClientOwnedResponse(retried, client);
    }

    /// <summary>
    /// Copies method/target/headers/content so the retry asks for exactly what the first attempt asked
    /// for. Content is buffered first: a consumed stream would send an empty body on the retry.
    /// </summary>
    private static async Task<HttpRequestMessage> CloneAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var clone = new HttpRequestMessage(request.Method, request.RequestUri)
        {
            Version = request.Version,
            VersionPolicy = request.VersionPolicy
        };

        foreach (var header in request.Headers)
        {
            clone.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        if (request.Content is not null)
        {
            var buffer = await request.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
            clone.Content = new ByteArrayContent(buffer);
            foreach (var header in request.Content.Headers)
            {
                clone.Content.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }
        }

        return clone;
    }

    /// <summary>
    /// A response that also owns the one-shot client the retry used, so disposing the response disposes
    /// the connection instead of leaking a socket per renewal.
    /// </summary>
    private sealed class ClientOwnedResponse : HttpResponseMessage
    {
        private readonly HttpClient _client;

        public ClientOwnedResponse(HttpResponseMessage inner, HttpClient client)
        {
            _client = client;
            StatusCode = inner.StatusCode;
            Version = inner.Version;
            ReasonPhrase = inner.ReasonPhrase;
            RequestMessage = inner.RequestMessage;
            foreach (var header in inner.Headers)
            {
                Headers.TryAddWithoutValidation(header.Key, header.Value);
            }

            // Detach the body BEFORE disposing the inner message: HttpResponseMessage.Dispose() also
            // disposes its Content, and the caller would then get a disposed stream. Renewal would look
            // successful while the page still could not read its data - the DEF-10 symptom again.
            Content = inner.Content;
            inner.Content = null;
            inner.Dispose();
        }

        protected override void Dispose(bool disposing)
        {
            // The inner response is already disposed in the constructor (its status, headers and content
            // stream were taken over), so only the one-shot client is left to release here.
            base.Dispose(disposing);
            if (disposing)
            {
                _client.Dispose();
            }
        }
    }
}
