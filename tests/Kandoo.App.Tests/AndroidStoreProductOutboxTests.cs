using System.Net;
using System.Text;
using System.Text.Json;
using Kandoo.App;
using Xunit;

namespace Kandoo.App.Tests;

public sealed class AndroidStoreProductOutboxTests : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(), "kandoo-android-outbox-tests", Guid.NewGuid().ToString("N"));
    private readonly Guid _storeId = Guid.NewGuid();

    public AndroidStoreProductOutboxTests()
    {
        Directory.CreateDirectory(_directory);
    }

    [Fact]
    public async Task CorruptQueueIsMovedAsideAndDoesNotBrickQueueReads()
    {
        var path = QueuePath();
        await File.WriteAllTextAsync(path, "{ this is not valid json");
        var outbox = CreateOutbox();

        Assert.Equal(0, await outbox.CountAsync());
        Assert.False(File.Exists(path));
        Assert.Single(Directory.GetFiles(_directory, "*.corrupt-*.json"));
    }

    [Fact]
    public async Task StructurallyInvalidQueueIsMovedAside()
    {
        var path = QueuePath();
        await File.WriteAllTextAsync(path, "[null]");
        var outbox = CreateOutbox();

        Assert.Equal(0, await outbox.CountAsync());
        Assert.False(File.Exists(path));
        Assert.Single(Directory.GetFiles(_directory, "*.corrupt-*.json"));
    }

    [Fact]
    public async Task PermanentRejectionIsQuarantinedAndDoesNotBlockLaterCreates()
    {
        var handler = new QueueHandler(
            _ => new HttpResponseMessage(HttpStatusCode.BadRequest)
            {
                Content = new StringContent("{\"code\":\"INVALID_PRODUCT\"}", Encoding.UTF8, "application/json")
            },
            _ => new HttpResponseMessage(HttpStatusCode.Created)
            {
                Content = new StringContent("{\"product\":{\"product_id\":\"accepted-product\"}}", Encoding.UTF8, "application/json")
            });
        var outbox = CreateOutbox(() => new HttpClient(handler));
        await outbox.EnqueueAsync(CreateRequest("bad-operation"));
        await outbox.EnqueueAsync(CreateRequest("good-operation"));

        var result = await outbox.SyncAsync(Settings());

        Assert.Equal(1, result.Rejected);
        Assert.Equal(1, result.Synced);
        Assert.Equal(0, result.Remaining);
        Assert.NotNull(result.Error);
        Assert.Equal(2, handler.RequestCount);

        using var rejected = JsonDocument.Parse(await File.ReadAllTextAsync(QueuePath() + ".rejected.json"));
        Assert.Equal(1, rejected.RootElement.GetArrayLength());
        Assert.Equal("bad-operation", rejected.RootElement[0].GetProperty("OperationId").GetString());
        Assert.Equal(0, await outbox.CountAsync());
    }

    [Fact]
    public async Task TransientServerFailureStopsBatchAndLeavesEveryCreateQueued()
    {
        var handler = new QueueHandler(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
        {
            Content = new StringContent("{\"code\":\"TEMPORARY\"}", Encoding.UTF8, "application/json")
        });
        var outbox = CreateOutbox(() => new HttpClient(handler));
        await outbox.EnqueueAsync(CreateRequest("first"));
        await outbox.EnqueueAsync(CreateRequest("second"));

        var result = await outbox.SyncAsync(Settings());

        Assert.Equal(2, result.Remaining);
        Assert.Equal(0, result.Synced);
        Assert.Equal(0, result.Rejected);
        Assert.Equal(1, handler.RequestCount);
        Assert.False(File.Exists(QueuePath() + ".rejected.json"));
    }

    [Fact]
    public async Task LostResponseReplayKeepsOperationIdAndCreatesOnlyOneProductEffect()
    {
        // Synthetic Hub commits the first operation, drops its response, then deduplicates the retry.
        var hub = new IdempotentHubStub();
        var outbox = CreateOutbox(() => new HttpClient(new IdempotentHubHandler(hub)));
        const string operationId = "lost-response-operation";
        await outbox.EnqueueAsync(CreateRequest(operationId));

        var firstAttempt = await outbox.SyncAsync(Settings());

        Assert.Equal(1, firstAttempt.Remaining);
        Assert.Equal(0, firstAttempt.Synced);
        Assert.Equal(1, await outbox.CountAsync());

        var retry = await outbox.SyncAsync(Settings());

        Assert.Equal(0, retry.Remaining);
        Assert.Equal(1, retry.Synced);
        Assert.Equal(1, hub.CreatedProductCount);
        Assert.Equal(new[] { operationId, operationId }, hub.OperationIds);
    }

    [Fact]
    public async Task FileGateIsNotHeldDuringHubRequestAndTimeoutIsShort()
    {
        var handler = new BlockingHandler(new HttpResponseMessage(HttpStatusCode.Created)
        {
            Content = new StringContent("{\"product\":{\"product_id\":\"created\"}}", Encoding.UTF8, "application/json")
        });
        var client = new HttpClient(handler);
        var outbox = CreateOutbox(() => client);
        await outbox.EnqueueAsync(CreateRequest("pending"));

        var sync = outbox.SyncAsync(Settings());
        await handler.RequestStarted.Task.WaitAsync(TimeSpan.FromSeconds(3));

        var count = await outbox.CountAsync().WaitAsync(TimeSpan.FromSeconds(1));
        await outbox.EnqueueAsync(CreateRequest("while-syncing")).WaitAsync(TimeSpan.FromSeconds(1));
        Assert.Equal(1, count);
        Assert.Equal(TimeSpan.FromSeconds(8), client.Timeout);

        handler.Release.TrySetResult(true);
        var result = await sync.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal(1, result.Synced);
        Assert.Equal(1, result.Remaining);
    }

    [Fact]
    public async Task StoreMismatchNeverSendsQueueToAnotherStore()
    {
        var handler = new QueueHandler(_ => new HttpResponseMessage(HttpStatusCode.Created));
        var outbox = CreateOutbox(() => new HttpClient(handler));
        await outbox.EnqueueAsync(CreateRequest("store-bound"));

        var result = await outbox.SyncAsync(Settings(Guid.NewGuid()));

        Assert.Equal(1, result.Remaining);
        Assert.Equal(0, handler.RequestCount);
        Assert.Contains("شناسهٔ فروشگاه", result.Error ?? string.Empty);
    }

    [Fact]
    public async Task ProductMetadataSurvivesOfflineQueueAndIsSentOnReplay()
    {
        string? requestBody = null;
        var handler = new QueueHandler(request =>
        {
            requestBody = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return new HttpResponseMessage(HttpStatusCode.Created)
            {
                Content = new StringContent("{\"product\":{\"product_id\":\"metadata-product\"}}", Encoding.UTF8, "application/json")
            };
        });
        var outbox = CreateOutbox(() => new HttpClient(handler));
        var request = CreateRequest("metadata-operation") with
        {
            Type = "کرومی",
            Color = "سبز",
            PurchasePriceRials = 900,
            GroupId = "group-balloons"
        };
        await outbox.EnqueueAsync(request);

        var result = await outbox.SyncAsync(Settings());

        Assert.Equal(1, result.Synced);
        Assert.Equal(0, result.Remaining);
        Assert.NotNull(requestBody);
        using var body = JsonDocument.Parse(requestBody!);
        Assert.Equal("metadata-operation", body.RootElement.GetProperty("operation_id").GetString());
        Assert.Equal("کرومی", body.RootElement.GetProperty("type").GetString());
        Assert.Equal("سبز", body.RootElement.GetProperty("color").GetString());
        Assert.Equal(900, body.RootElement.GetProperty("purchase_price_rials").GetInt64());
        Assert.Equal("group-balloons", body.RootElement.GetProperty("group_id").GetString());
    }

    private AndroidStoreProductOutbox CreateOutbox(Func<HttpClient>? clientFactory = null) =>
        new(_storeId, _directory, clientFactory);

    private string QueuePath() => Path.Combine(
        _directory, $"store-product-outbox-v1-{_storeId:D}.json");

    private HubConnectionSettings Settings(Guid? storeId = null) =>
        new("http://127.0.0.1:5077", storeId ?? _storeId, "test-session-token");

    private static ProductEditorCreateRequest CreateRequest(string operationId) =>
        new("Test product", 1200, 1000, OperationId: operationId);

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    private sealed class QueueHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage>[] _responses;
        private int _requestCount;

        public QueueHandler(params Func<HttpRequestMessage, HttpResponseMessage>[] responses)
        {
            _responses = responses;
        }

        public int RequestCount => Volatile.Read(ref _requestCount);

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var index = Interlocked.Increment(ref _requestCount) - 1;
            if (index >= _responses.Length)
            {
                throw new InvalidOperationException("Unexpected extra HTTP request.");
            }
            return Task.FromResult(_responses[index](request));
        }
    }

    private sealed class IdempotentHubStub
    {
        private readonly HashSet<string> _createdOperationIds = new(StringComparer.Ordinal);

        public List<string> OperationIds { get; } = new();
        public int CreatedProductCount => _createdOperationIds.Count;

        public async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            using var body = JsonDocument.Parse(
                await request.Content!.ReadAsStringAsync(cancellationToken));
            var operationId = body.RootElement.GetProperty("operation_id").GetString()!;
            OperationIds.Add(operationId);
            _createdOperationIds.Add(operationId);

            if (OperationIds.Count == 1)
            {
                throw new HttpRequestException("Synthetic response loss after Hub commit.");
            }

            return new HttpResponseMessage(HttpStatusCode.Created)
            {
                Content = new StringContent(
                    "{\"product\":{\"product_id\":\"idempotent-product\"}}",
                    Encoding.UTF8,
                    "application/json")
            };
        }
    }

    private sealed class IdempotentHubHandler(IdempotentHubStub hub) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) => hub.SendAsync(request, cancellationToken);
    }

    private sealed class BlockingHandler(HttpResponseMessage response) : HttpMessageHandler
    {
        public TaskCompletionSource<bool> RequestStarted { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<bool> Release { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestStarted.TrySetResult(true);
            await Release.Task.WaitAsync(cancellationToken);
            return response;
        }
    }
}
