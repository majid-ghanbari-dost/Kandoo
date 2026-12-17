using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;

namespace Kandoo.App.Logic;

/// <summary>
/// Renews an expired owner session and retries one marked Hub request. Customer/public-token
/// requests are never renewed with the store owner's credentials.
/// </summary>
public sealed class OwnerSessionRenewalHandler : DelegatingHandler
{
    private readonly Func<CancellationToken, Task<bool>> _renewOwnerSession;
    private readonly Func<DeviceTokenRecord?> _loadCurrentToken;

    public OwnerSessionRenewalHandler()
        : this(new HttpClientHandler(), RenewSavedOwnerSessionAsync, LoadSavedOwnerToken)
    {
    }

    public OwnerSessionRenewalHandler(
        HttpMessageHandler innerHandler,
        Func<CancellationToken, Task<bool>> renewOwnerSession,
        Func<DeviceTokenRecord?> loadCurrentToken)
        : base(innerHandler ?? throw new ArgumentNullException(nameof(innerHandler)))
    {
        _renewOwnerSession = renewOwnerSession ?? throw new ArgumentNullException(nameof(renewOwnerSession));
        _loadCurrentToken = loadCurrentToken ?? throw new ArgumentNullException(nameof(loadCurrentToken));
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        byte[]? body = null;
        KeyValuePair<string, IEnumerable<string>>[] contentHeaders = Array.Empty<KeyValuePair<string, IEnumerable<string>>>();
        if (request.Content is not null)
        {
            body = await request.Content.ReadAsByteArrayAsync(cancellationToken);
            contentHeaders = request.Content.Headers
                .Select(header => new KeyValuePair<string, IEnumerable<string>>(header.Key, header.Value.ToArray()))
                .ToArray();
        }

        var response = await base.SendAsync(request, cancellationToken);
        if (response.StatusCode != HttpStatusCode.Unauthorized ||
            !request.Options.TryGetValue(HubApiUtilities.OwnerSessionRequestOption, out var isOwnerRequest) ||
            !isOwnerRequest ||
            request.RequestUri is null ||
            !TryGetStoreId(request.RequestUri, out var storeId))
        {
            return response;
        }

        var requestToken = request.Headers.Authorization?.Parameter;
        if (string.IsNullOrWhiteSpace(requestToken))
            return response;

        var current = _loadCurrentToken();
        if (current is null || current.StoreId != storeId)
            return response;

        if (TokensEqual(requestToken, current.Token))
        {
            try
            {
                _ = await _renewOwnerSession(cancellationToken);
            }
            catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or
                IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidOperationException)
            {
                if (cancellationToken.IsCancellationRequested)
                    throw;
                System.Diagnostics.Debug.WriteLine("Owner session renewal after 401 failed: " + exception.Message);
            }

            var refreshed = _loadCurrentToken();
            if (refreshed is null || refreshed.StoreId != storeId ||
                TokensEqual(refreshed.Token, requestToken))
            {
                return response;
            }

            current = refreshed;
        }

        if (TokensEqual(current.Token, requestToken))
            return response;

        using var retry = CloneRequest(request, body, contentHeaders, current.Token);
        response.Dispose();
        return await base.SendAsync(retry, cancellationToken);
    }

    private static HttpRequestMessage CloneRequest(
        HttpRequestMessage source,
        byte[]? body,
        IReadOnlyList<KeyValuePair<string, IEnumerable<string>>> contentHeaders,
        string token)
    {
        var clone = new HttpRequestMessage(source.Method, source.RequestUri)
        {
            Version = source.Version,
            VersionPolicy = source.VersionPolicy
        };

        foreach (var header in source.Headers)
        {
            if (string.Equals(header.Key, "Authorization", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(header.Key, "Host", StringComparison.OrdinalIgnoreCase))
                continue;
            clone.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        clone.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        clone.Options.Set(HubApiUtilities.OwnerSessionRequestOption, true);

        if (body is not null)
        {
            clone.Content = new ByteArrayContent(body);
            foreach (var header in contentHeaders)
                clone.Content.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        return clone;
    }

    private static bool TryGetStoreId(Uri uri, out Guid storeId)
    {
        storeId = Guid.Empty;
        var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return segments.Length >= 3 &&
            string.Equals(segments[0], "v1", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(segments[1], "stores", StringComparison.OrdinalIgnoreCase) &&
            Guid.TryParse(segments[2], out storeId) &&
            storeId != Guid.Empty;
    }

    private static bool TokensEqual(string first, string second)
    {
        var left = Encoding.UTF8.GetBytes(first);
        var right = Encoding.UTF8.GetBytes(second);
        return left.Length == right.Length && CryptographicOperations.FixedTimeEquals(left, right);
    }

    // PO 2026-12-16: the production renewal also heals a Hub that refuses the proof (see
    // OwnerSessionRenewal.RenewWithRecoveryAsync); tests inject their own renewal function.
    private static Task<bool> RenewSavedOwnerSessionAsync(CancellationToken cancellationToken)
    {
        var folder = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return OwnerSessionRenewal.RenewWithRecoveryAsync(folder, cancellationToken);
    }

    private static DeviceTokenRecord? LoadSavedOwnerToken()
    {
        var folder = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return new SharedTokenFile(folder).Load();
    }
}
