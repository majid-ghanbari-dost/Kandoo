using System.Net.Http.Headers;
using System.Text.Json;

namespace Kandoo.App;

public sealed class HubProductDataSource : IProductDataSource
{
    public const int MaxHubPageSize = 100;
    public const int DefaultFullCatalogMaxItems = 5_000;

    private readonly HttpClient _client;
    private readonly HubConnectionSettings _settings;
    private readonly string _baseUrl;

    public HubProductDataSource(HttpClient client, HubConnectionSettings settings)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _baseUrl = HubApiUtilities.ValidatedBaseUrl(settings);

        if (string.IsNullOrWhiteSpace(settings.SessionToken))
        {
            throw new ArgumentException("A Hub session token is required for real product data.", nameof(settings));
        }
    }

    public Task<IReadOnlyList<ProductRow>> LoadProductsAsync(
        string? groupId,
        CancellationToken cancellationToken = default) =>
        LoadProductsAsync(groupId, query: null, limit: null, cancellationToken);

    public Task<IReadOnlyList<ProductRow>> LoadAllProductsAsync(
        string? groupId = null,
        string? query = null,
        int maxItems = DefaultFullCatalogMaxItems,
        CancellationToken cancellationToken = default) =>
        LoadProductsAsync(
            groupId,
            query,
            limit: Math.Max(1, maxItems),
            cancellationToken);

    public async Task<IReadOnlyList<ProductRow>> LoadProductsAsync(
        string? groupId,
        string? query,
        int? limit = null,
        CancellationToken cancellationToken = default)
    {
        // Preserve single-request default behavior when caller omits `limit` (expected by contract tests).
        if (limit is not int requestedLimit || requestedLimit <= 0)
        {
            var singlePage = await FetchPageAsync(groupId, query, pageLimit: null, cursor: null, cancellationToken);
            return singlePage.Items;
        }

        // HubProductCatalogService.List strictly enforces `limit` in [1..100]; paginate via `next_cursor`
        // so callers requesting 200 or full-store catalogs never trigger HTTP 400 VALIDATION_ERROR.
        var accumulated = new List<ProductRow>(Math.Min(requestedLimit, MaxHubPageSize));
        var seenCursors = new HashSet<string>(StringComparer.Ordinal);
        string? cursor = null;

        while (accumulated.Count < requestedLimit)
        {
            var remaining = requestedLimit - accumulated.Count;
            var pageLimit = Math.Min(remaining, MaxHubPageSize);
            var page = await FetchPageAsync(groupId, query, pageLimit, cursor, cancellationToken);
            if (page.Items.Count == 0)
            {
                break;
            }

            foreach (var row in page.Items)
            {
                if (accumulated.Count >= requestedLimit)
                {
                    break;
                }

                accumulated.Add(row);
            }

            if (string.IsNullOrWhiteSpace(page.NextCursor) || !seenCursors.Add(page.NextCursor!))
            {
                break;
            }

            cursor = page.NextCursor;
        }

        return accumulated;
    }

    private async Task<(IReadOnlyList<ProductRow> Items, string? NextCursor)> FetchPageAsync(
        string? groupId,
        string? query,
        int? pageLimit,
        string? cursor,
        CancellationToken cancellationToken)
    {
        var queryParams = new List<string>(4);
        if (!string.IsNullOrWhiteSpace(groupId))
        {
            queryParams.Add($"group_id={Uri.EscapeDataString(groupId.Trim())}");
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            queryParams.Add($"query={Uri.EscapeDataString(query.Trim())}");
        }

        if (pageLimit is int boundedLimit && boundedLimit > 0)
        {
            queryParams.Add($"limit={Math.Min(boundedLimit, MaxHubPageSize)}");
        }

        if (!string.IsNullOrWhiteSpace(cursor))
        {
            queryParams.Add($"cursor={Uri.EscapeDataString(cursor.Trim())}");
        }

        var url = $"{_baseUrl}/v1/stores/{_settings.StoreId:D}/products";
        if (queryParams.Count > 0)
        {
            url += "?" + string.Join("&", queryParams);
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        // PO 2026-12-16 root cause (HTTP 401 on the product list): this was the one Hub call that set
        // the Bearer header by hand and so never carried the owner-session mark. The renewal handler
        // renews and retries ONLY marked requests, so an expired session was never healed here while
        // every other screen was. Authorize() sets the header AND the mark.
        HubApiUtilities.Authorize(request, _settings);
        using var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Hub product request failed with HTTP {(int)response.StatusCode}.");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        var items = ProductMapper.Map(document.RootElement);
        string? nextCursor = null;
        if (document.RootElement.ValueKind == JsonValueKind.Object &&
            document.RootElement.TryGetProperty("next_cursor", out var cursorElement) &&
            cursorElement.ValueKind == JsonValueKind.String)
        {
            nextCursor = cursorElement.GetString();
        }

        return (items, nextCursor);
    }
}
