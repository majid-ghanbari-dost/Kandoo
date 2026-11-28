using System.Text.Json;
using Microsoft.Maui.Storage;

namespace Kandoo.App;

/// <summary>
/// Durable, per-store queue for product registrations entered while the Hub is
/// unreachable. Each entry retains its original idempotency key during retries.
/// </summary>
internal sealed class AndroidStoreProductOutbox
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly string _path;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public AndroidStoreProductOutbox(Guid storeId)
    {
        if (storeId == Guid.Empty)
        {
            throw new ArgumentException("A store ID is required for the offline outbox.", nameof(storeId));
        }

        _path = Path.Combine(
            FileSystem.AppDataDirectory,
            $"store-product-outbox-v1-{storeId:D}.json");
    }

    public async Task<int> CountAsync()
    {
        await _gate.WaitAsync();
        try
        {
            return (await ReadAsync()).Count;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task EnqueueAsync(ProductEditorCreateRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var operationId = string.IsNullOrWhiteSpace(request.OperationId)
            ? $"android-prod-create-{Guid.NewGuid():N}"
            : request.OperationId.Trim();
        var pending = new PendingProductCreate(
            operationId,
            request with { OperationId = operationId },
            DateTimeOffset.UtcNow);

        await _gate.WaitAsync();
        try
        {
            var queue = await ReadAsync();
            if (queue.All(item => !string.Equals(item.OperationId, operationId, StringComparison.Ordinal)))
            {
                queue.Add(pending);
                await WriteAsync(queue);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<ProductOutboxSyncResult> SyncAsync(HubConnectionSettings? settings)
    {
        if (settings is null || string.IsNullOrWhiteSpace(settings.BaseUrl) ||
            settings.StoreId == Guid.Empty || string.IsNullOrWhiteSpace(settings.SessionToken))
        {
            return new ProductOutboxSyncResult(0, 0, "تنظیمات Hub ناقص است.");
        }

        await _gate.WaitAsync();
        try
        {
            var queue = await ReadAsync();
            var synced = 0;
            using var client = new HttpClient();
            var source = new HubProductEditorDataSource(client, settings);
            foreach (var pending in queue.ToArray())
            {
                try
                {
                    // A stable operation ID makes replay safe if the response was
                    // lost after the Hub had already committed the registration.
                    await source.CreateProductDetailedAsync(
                        pending.Request with { OperationId = pending.OperationId });
                    queue.RemoveAll(item => string.Equals(
                        item.OperationId, pending.OperationId, StringComparison.Ordinal));
                    synced++;
                    await WriteAsync(queue);
                }
                catch (Exception exception) when (IsExpected(exception))
                {
                    return new ProductOutboxSyncResult(queue.Count, synced, exception.Message);
                }
            }

            return new ProductOutboxSyncResult(queue.Count, synced, null);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<List<PendingProductCreate>> ReadAsync()
    {
        if (!File.Exists(_path))
        {
            return new List<PendingProductCreate>();
        }

        await using var stream = File.OpenRead(_path);
        return await JsonSerializer.DeserializeAsync<List<PendingProductCreate>>(stream, JsonOptions)
               ?? new List<PendingProductCreate>();
    }

    private async Task WriteAsync(List<PendingProductCreate> queue)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var temporaryPath = _path + ".tmp";
        await using (var stream = File.Create(temporaryPath))
        {
            await JsonSerializer.SerializeAsync(stream, queue, JsonOptions);
            await stream.FlushAsync();
        }
        File.Move(temporaryPath, _path, overwrite: true);
    }

    private static bool IsExpected(Exception exception) => exception is ArgumentException or
        FormatException or HttpRequestException or InvalidOperationException or JsonException or
        TaskCanceledException;

    private sealed record PendingProductCreate(
        string OperationId,
        ProductEditorCreateRequest Request,
        DateTimeOffset QueuedAt);
}

internal sealed record ProductOutboxSyncResult(int Remaining, int Synced, string? Error);
