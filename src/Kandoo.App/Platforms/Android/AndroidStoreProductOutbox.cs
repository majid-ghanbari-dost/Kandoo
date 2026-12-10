using System.Globalization;
using System.Text.Json;
using Kandoo.App.Logic;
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

    private static readonly TimeSpan HubRequestTimeout = TimeSpan.FromSeconds(8);
    private readonly string _path;
    private readonly Func<HttpClient> _clientFactory;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly SemaphoreSlim _syncGate = new(1, 1);

    public AndroidStoreProductOutbox(Guid storeId)
        : this(storeId, FileSystem.AppDataDirectory, CreateHubClient)
    {
    }

    internal AndroidStoreProductOutbox(
        Guid storeId,
        string appDataDirectory,
        Func<HttpClient>? clientFactory = null)
    {
        if (storeId == Guid.Empty)
        {
            throw new ArgumentException("A store ID is required for the offline outbox.", nameof(storeId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(appDataDirectory);
        StoreId = storeId;
        _path = Path.Combine(appDataDirectory, $"store-product-outbox-v1-{storeId:D}.json");
        _clientFactory = clientFactory ?? CreateHubClient;
    }

    public Guid StoreId { get; }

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
                await WriteAsync(_path, queue);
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
            return new ProductOutboxSyncResult(0, 0, "اتصال به سرویس کندو آماده نیست.");
        }

        if (settings.StoreId != StoreId)
        {
            return new ProductOutboxSyncResult(
                await CountAsync(), 0, "شناسهٔ فروشگاه با صف آفلاین یکسان نیست؛ همگام‌سازی متوقف شد.");
        }

        // Serialize replays, but never hold the file gate during LAN I/O. Count and
        // enqueue remain responsive while the Hub is slow or unreachable.
        await _syncGate.WaitAsync();
        try
        {
            var snapshot = await ReadQueueSnapshotAsync();
            if (snapshot.Count == 0)
            {
                return new ProductOutboxSyncResult(0, 0, null);
            }

            using var client = _clientFactory();
            client.Timeout = HubRequestTimeout;
            var source = new HubProductEditorDataSource(client, settings);
            var synced = 0;
            var rejected = 0;

            foreach (var pending in snapshot)
            {
                if (!await IsStillQueuedAsync(pending.OperationId))
                {
                    continue;
                }

                try
                {
                    // Keep this OperationId stable across retries: HubProductCatalogService
                    // deduplicates it (OperationIdConflict on reuse), so a lost response
                    // cannot create a second product; at-least-once replay has exactly-once effect.
                    await source.CreateProductDetailedAsync(
                        pending.Request with { OperationId = pending.OperationId });
                    await RemoveAsync(pending.OperationId);
                    synced++;
                }
                catch (Exception exception) when (IsTransientFailure(exception))
                {
                    var remaining = await CountAsync();
                    var message = rejected == 0
                        ? HubServiceMessages.UnavailableMessage
                        : $"{rejected} کالا برای بررسی نگه‌داری شد؛ سرویس کندو در دسترس نیست و همگام‌سازی دوباره تلاش می‌شود.";
                    return new ProductOutboxSyncResult(remaining, synced, message, rejected);
                }
                catch (Exception exception) when (IsPermanentItemFailure(exception))
                {
                    await QuarantineAsync(pending, exception.Message);
                    rejected++;
                }
            }

            var finalCount = await CountAsync();
            var error = rejected == 0
                ? null
                : $"{rejected} کالا برای بررسی نگه‌داری شد؛ کالاهای بعدی همگام‌سازی شدند.";
            return new ProductOutboxSyncResult(finalCount, synced, error, rejected);
        }
        finally
        {
            _syncGate.Release();
        }
    }

    private async Task<List<PendingProductCreate>> ReadQueueSnapshotAsync()
    {
        await _gate.WaitAsync();
        try
        {
            return (await ReadAsync()).ToList();
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<bool> IsStillQueuedAsync(string operationId)
    {
        await _gate.WaitAsync();
        try
        {
            return (await ReadAsync()).Any(item => string.Equals(
                item.OperationId, operationId, StringComparison.Ordinal));
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task RemoveAsync(string operationId)
    {
        await _gate.WaitAsync();
        try
        {
            var queue = await ReadAsync();
            if (queue.RemoveAll(item => string.Equals(
                    item.OperationId, operationId, StringComparison.Ordinal)) > 0)
            {
                await WriteAsync(_path, queue);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task QuarantineAsync(PendingProductCreate pending, string reason)
    {
        await _gate.WaitAsync();
        try
        {
            var queue = await ReadAsync();
            if (!queue.Any(item => string.Equals(
                    item.OperationId, pending.OperationId, StringComparison.Ordinal)))
            {
                return;
            }

            var rejectedPath = _path + ".rejected.json";
            var rejectedItems = await ReadRejectedAsync(rejectedPath);
            if (rejectedItems.All(item => !string.Equals(
                    item.OperationId, pending.OperationId, StringComparison.Ordinal)))
            {
                rejectedItems.Add(new RejectedProductCreate(
                    pending.OperationId,
                    pending.Request,
                    pending.QueuedAt,
                    DateTimeOffset.UtcNow,
                    reason));
                // Write the dead letter first. If the following queue update fails,
                // a retry de-duplicates it and can safely finish removing the item.
                await WriteAsync(rejectedPath, rejectedItems);
            }

            queue.RemoveAll(item => string.Equals(
                item.OperationId, pending.OperationId, StringComparison.Ordinal));
            await WriteAsync(_path, queue);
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

        try
        {
            List<PendingProductCreate?>? queue;
            await using (var stream = File.OpenRead(_path))
            {
                queue = await JsonSerializer.DeserializeAsync<List<PendingProductCreate?>>(stream, JsonOptions);
            }

            if (queue is null || queue.Any(item => item is null ||
                    string.IsNullOrWhiteSpace(item.OperationId) || item.Request is null))
            {
                MoveAsideCorruptFile(_path);
                return new List<PendingProductCreate>();
            }

            return queue.Select(item => item!).ToList();
        }
        catch (JsonException)
        {
            MoveAsideCorruptFile(_path);
            return new List<PendingProductCreate>();
        }
    }

    private static async Task<List<RejectedProductCreate>> ReadRejectedAsync(string path)
    {
        if (!File.Exists(path))
        {
            return new List<RejectedProductCreate>();
        }

        try
        {
            List<RejectedProductCreate?>? rejected;
            await using (var stream = File.OpenRead(path))
            {
                rejected = await JsonSerializer.DeserializeAsync<List<RejectedProductCreate?>>(stream, JsonOptions);
            }

            if (rejected is null || rejected.Any(item => item is null ||
                    string.IsNullOrWhiteSpace(item.OperationId) || item.Request is null))
            {
                MoveAsideCorruptFile(path);
                return new List<RejectedProductCreate>();
            }

            return rejected.Select(item => item!).ToList();
        }
        catch (JsonException)
        {
            MoveAsideCorruptFile(path);
            return new List<RejectedProductCreate>();
        }
    }

    private static void MoveAsideCorruptFile(string path)
    {
        var directory = Path.GetDirectoryName(path)!;
        var fileName = Path.GetFileNameWithoutExtension(path);
        var extension = Path.GetExtension(path);
        var asidePath = Path.Combine(
            directory,
            $"{fileName}.corrupt-{DateTimeOffset.UtcNow:yyyyMMddTHHmmssfffZ}-{Guid.NewGuid():N}{extension}");
        File.Move(path, asidePath);
    }

    private static async Task WriteAsync<T>(string path, List<T> items)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporaryPath = path + ".tmp";
        await using (var stream = File.Create(temporaryPath))
        {
            await JsonSerializer.SerializeAsync(stream, items, JsonOptions);
            await stream.FlushAsync();
        }
        File.Move(temporaryPath, path, overwrite: true);
    }

    private static HttpClient CreateHubClient() => new();

    private static bool IsPermanentItemFailure(Exception exception) => exception is
        ArgumentException or FormatException or JsonException or InvalidOperationException;

    private static bool IsTransientFailure(Exception exception)
    {
        if (exception is HttpRequestException or TaskCanceledException or JsonException)
        {
            return true;
        }

        if (exception is not InvalidOperationException)
        {
            return false;
        }

        var status = TryGetHttpStatus(exception.Message);
        return status is 408 or 429 or >= 500 and <= 599;
    }

    private static int? TryGetHttpStatus(string message)
    {
        var marker = message.IndexOf("HTTP ", StringComparison.OrdinalIgnoreCase);
        if (marker < 0)
        {
            return null;
        }

        var valueStart = marker + "HTTP ".Length;
        return valueStart + 3 <= message.Length &&
               int.TryParse(message.AsSpan(valueStart, 3), NumberStyles.None, CultureInfo.InvariantCulture, out var status)
            ? status
            : null;
    }

    private sealed record PendingProductCreate(
        string OperationId,
        ProductEditorCreateRequest Request,
        DateTimeOffset QueuedAt);

    private sealed record RejectedProductCreate(
        string OperationId,
        ProductEditorCreateRequest Request,
        DateTimeOffset QueuedAt,
        DateTimeOffset RejectedAt,
        string Reason);
}

internal sealed record ProductOutboxSyncResult(
    int Remaining,
    int Synced,
    string? Error,
    int Rejected = 0);
