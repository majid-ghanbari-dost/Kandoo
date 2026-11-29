using System.Net;
using Kandoo.Core;
using Kandoo.Hub;
using Xunit;

namespace Kandoo.Hub.Tests;

/// <summary>
/// C-PLAT backlog item 3: replication reliability. Three things are pinned here because they are
/// what the owner pays for when they break: the queue keeps retrying on its own, a dead link cannot
/// produce a retry storm, and the chip tells the truth about the backlog.
/// </summary>
public sealed class HubReplicationWorkerTests
{
    private static readonly Guid StoreId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid WriterDeviceId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    /// <summary>An always-healthy Cloud that acknowledges whatever it is sent.</summary>
    private sealed class AcceptingTransport : ICloudReplicationTransport
    {
        public int Calls { get; private set; }

        public Task<CloudTransportResponse> SendAsync(ReplicationBatch batch, CancellationToken cancellationToken)
        {
            Calls++;
            var last = batch.Entries![^1];
            return Task.FromResult(Accepted(last.OperationSeq, last.EntryHash));
        }
    }

    /// <summary>Fails a scripted number of times, then accepts: models a link that comes back.</summary>
    private sealed class FlakyTransport : ICloudReplicationTransport
    {
        private int _failuresLeft;

        public FlakyTransport(int failures) => _failuresLeft = failures;

        public Task<CloudTransportResponse> SendAsync(ReplicationBatch batch, CancellationToken cancellationToken)
        {
            if (_failuresLeft > 0)
            {
                _failuresLeft--;
                throw new HttpRequestException("no route to host");
            }

            var last = batch.Entries![^1];
            return Task.FromResult(Accepted(last.OperationSeq, last.EntryHash));
        }
    }

    // The Cloud acknowledgement contract the client actually validates: an ACCEPTED status, the
    // accepted sequence and the head entry hash of the batch it accepted. Getting this wrong is why
    // these two tests failed first: the client answered INCOMPLETE_ACKNOWLEDGEMENT and kept retrying.
    private static CloudTransportResponse Accepted(long throughSequence, string headHash) =>
        new(HttpStatusCode.OK, HubJson.Element(new
        {
            status = "ACCEPTED",
            accepted_through_seq = throughSequence,
            head_entry_hash = headHash
        }));

    private sealed class FailingTransport : ICloudReplicationTransport
    {
        public int Calls { get; private set; }
        public Task<CloudTransportResponse> SendAsync(ReplicationBatch batch, CancellationToken cancellationToken)
        {
            Calls++;
            throw new HttpRequestException("no route to host");
        }
    }

    private sealed class ManualClock : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = new(2026, 11, 28, 10, 0, 0, TimeSpan.Zero);
    }

    /// <summary>A source whose outbox drains on acknowledgement, like the SQLite outbox does.</summary>
    private sealed class InMemorySource : IHubReplicationSource
    {
        private readonly List<long> _pending = new();
        public List<long> Acknowledged { get; } = new();

        public InMemorySource(int entries)
        {
            for (var sequence = 1; sequence <= entries; sequence++) { _pending.Add(sequence); }
        }

        public int GetOutboxDepth(Guid storeId) => _pending.Count;
        public bool IsWriterFenced(Guid storeId) => false;

        public ReplicationBatch? ReadBatch(Guid storeId, int maxEntries, int maxBytes)
        {
            if (_pending.Count == 0) { return null; }
            var batch = _pending.Take(Math.Min(maxEntries, _pending.Count)).ToArray();
            return ReplicationBatch.Create(
                new HubWriterIdentity(WriterDeviceId, 1),
                StoreId,
                batch.Select(Entry).ToList());
        }

        public void Acknowledge(Guid storeId, long throughSequence, string headEntryHash, DateTimeOffset acknowledgedAt)
        {
            Acknowledged.Add(throughSequence);
            _pending.RemoveAll(sequence => sequence <= throughSequence);
        }

        public string? GetDeviceSecret(Guid storeId, Guid deviceId) => "test-device-secret";
        public void MarkWriterFenced(Guid storeId, HubWriterIdentity identity, string code) { }

        // A deterministic hash per sequence: the real outbox chains entry hashes, and the batch id
        // is derived from the last one, which is what makes a retry carry the same idempotency key.
        private static ReplicationLogEntry Entry(long sequence) => new()
        {
            ProtocolVersion = "0",
            StoreId = StoreId,
            WriterDeviceId = WriterDeviceId,
            WriterEpoch = 1,
            OperationSeq = sequence,
            PreviousEntryHash = sequence == 1 ? new string('0', 64) : Hash(sequence - 1),
            EntryHash = Hash(sequence),
            OperationId = Guid.NewGuid().ToString("D"),
            DeviceId = Guid.Parse("44444444-4444-4444-4444-444444444444"),
            OperationType = "invoice.issue",
            RequestHash = "req-hash-" + sequence,
            Payload = HubJson.Element(new { sequence }),
            Outcome = HubJson.Element(new { }),
            ResponseSnapshot = HubJson.Element(new { }),
            HubRecordedAt = "2026-11-28T10:00:00Z"
        };

        private static string Hash(long sequence) =>
            (sequence.ToString("x8") + new string('b', 56));
    }

    private static (HubReplicationWorker Worker, HubReplicationState State, ManualClock Clock)
        BuildWorker(IHubReplicationSource source, ICloudReplicationTransport transport, int maxAttempts = 1)
    {
        var clock = new ManualClock();
        var state = new HubReplicationState();
        var client = new HubCloudReplicationClient(
            source,
            transport,
            new HubReplicationOptions { MaxAttempts = maxAttempts, DelayAsync = (_, _) => Task.CompletedTask },
            clock);
        var worker = new HubReplicationWorker(
            client, source, state, new HubReplicationWorkerOptions { MaxAttempts = maxAttempts }, clock, StoreId);
        return (worker, state, clock);
    }

    [Fact]
    public async Task ATick_PushesTheOutbox_AndDrainsIt()
    {
        var source = new InMemorySource(3);
        var transport = new AcceptingTransport();
        var (worker, state, clock) = BuildWorker(source, transport);

        var result = await worker.TickAsync();

        Assert.False(result.Retryable);
        Assert.Single(source.Acknowledged);
        Assert.Equal(0, source.GetOutboxDepth(StoreId));
        Assert.Equal(0, state.Current.ConsecutiveFailures);
        Assert.Equal("SYNCED", state.Current.ChipState(clock.UtcNow));
    }

    [Fact]
    public async Task AnUnreachableCloud_LeavesTheQueueIntact_AndTheChipSaysOffline()
    {
        var source = new InMemorySource(2);
        var transport = new FailingTransport();
        var (worker, state, clock) = BuildWorker(source, transport);

        var result = await worker.TickAsync();

        Assert.True(result.Retryable);
        // Nothing is lost: the operations are still queued for the next tick.
        Assert.Equal(2, source.GetOutboxDepth(StoreId));
        Assert.Empty(source.Acknowledged);
        Assert.True(state.Current.ConsecutiveFailures > 0);
        Assert.Equal("OFFLINE", state.Current.ChipState(clock.UtcNow));
    }

    [Fact]
    public async Task ASuccess_ClearsTheFailureCount_SoTheChipReturnsToSynced()
    {
        var source = new InMemorySource(1);
        var transport = new FlakyTransport(failures: 1);
        var (worker, state, clock) = BuildWorker(source, transport);

        await worker.TickAsync();
        Assert.Equal("OFFLINE", state.Current.ChipState(clock.UtcNow));

        await worker.TickAsync();

        Assert.Equal(0, state.Current.ConsecutiveFailures);
        Assert.Equal(0, source.GetOutboxDepth(StoreId));
        Assert.Equal("SYNCED", state.Current.ChipState(clock.UtcNow));
    }

    [Fact]
    public void TheSameQueuedOperations_ProduceTheSameBatchId_SoARetryIsIdempotent()
    {
        // The batch id is the Idempotency-Key the Cloud deduplicates on. If a retry of the same
        // operations produced a new id, a lost acknowledgement would duplicate the sale in the Cloud.
        var source = new InMemorySource(2);

        var first = source.ReadBatch(StoreId, 10, 1_000_000)!;
        var second = source.ReadBatch(StoreId, 10, 1_000_000)!;

        Assert.Equal(first.BatchId, second.BatchId);
        Assert.Equal(
            first.Entries!.Select(entry => entry.OperationSeq),
            second.Entries!.Select(entry => entry.OperationSeq));
    }

    [Theory]
    [InlineData(1, 30)]     // 30 s
    [InlineData(2, 60)]     // 1 min
    [InlineData(3, 120)]    // 2 min
    [InlineData(4, 240)]    // 4 min
    [InlineData(9, 900)]    // capped at 15 min
    [InlineData(50, 900)]   // still capped
    public void Backoff_GrowsThenCaps_SoADeadLinkDoesNotSpin(int failures, int expectedSeconds)
    {
        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), HubReplicationWorker.BackoffFor(failures));
    }

    [Fact]
    public void Backoff_IsZero_WhenThereIsNoFailure()
    {
        Assert.Equal(TimeSpan.Zero, HubReplicationWorker.BackoffFor(0));
        Assert.Equal(TimeSpan.Zero, HubReplicationWorker.BackoffFor(-1));
    }

    [Fact]
    public void ChipState_DoesNotClaimOffline_ForAQueueThatIsDraining()
    {
        var now = new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);
        var draining = new HubReplicationSnapshot(
            OutboxDepth: 3,
            LastAttemptAt: now.AddSeconds(-10),
            LastSuccessAt: now.AddSeconds(-10),
            NextAttemptAt: null,
            LastStatus: "PARTIAL",
            LastReason: null,
            ConsecutiveFailures: 0,
            ObservedAt: now);

        Assert.Equal("PENDING", draining.ChipState(now));
    }

    [Fact]
    public void ChipState_NeverReadsSynced_BeforeTheFirstSuccessfulPush()
    {
        var now = new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);
        Assert.Equal("NEVER_RUN", HubReplicationSnapshot.Initial.ChipState(now));
    }

    [Fact]
    public void ChipState_GoesIdle_WhenTheLastSuccessIsOld_AndTheQueueIsEmpty()
    {
        var now = new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);
        var stale = new HubReplicationSnapshot(0, now.AddHours(-2), now.AddHours(-2), null, "IDLE", null, 0, now);
        Assert.Equal("IDLE", stale.ChipState(now));
    }

    /// <summary>
    /// Throws an exception the client's transport filter does NOT catch: the Q-REVIEW-PR40-PR41
    /// finding-1 class, where an unexpected exception escapes ReplicateAsync entirely.
    /// </summary>
    private sealed class ExplodingTransport : ICloudReplicationTransport
    {
        public Task<CloudTransportResponse> SendAsync(ReplicationBatch batch, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("malformed acknowledgement shape");
    }

    /// <summary>An outbox source whose depth read throws, as a corrupt SQLite read would.</summary>
    private sealed class ExplodingSource : IHubReplicationSource
    {
        public int GetOutboxDepth(Guid storeId) => throw new InvalidOperationException("outbox read failed");
        public bool IsWriterFenced(Guid storeId) => false;
        public ReplicationBatch? ReadBatch(Guid storeId, int maxEntries, int maxBytes) => null;
        public void Acknowledge(Guid storeId, long throughSequence, string headEntryHash, DateTimeOffset acknowledgedAt) { }
        public string? GetDeviceSecret(Guid storeId, Guid deviceId) => "test-device-secret";
        public void MarkWriterFenced(Guid storeId, HubWriterIdentity identity, string code) { }
    }

    [Fact]
    public async Task AnUnexpectedClientException_IsRecordedAsRetryableFailure_SoTheBackoffProgresses()
    {
        var source = new InMemorySource(2);
        var transport = new ExplodingTransport();
        var (worker, state, clock) = BuildWorker(source, transport);

        var result = await worker.TickAsync();

        Assert.True(result.Retryable);
        Assert.Equal("RETRY_REQUIRED", result.Status);
        Assert.Equal("InvalidOperationException", result.ErrorCode);
        Assert.Equal(1, state.Current.ConsecutiveFailures);
        Assert.Equal("InvalidOperationException", state.Current.LastReason);
        Assert.Equal("OFFLINE", state.Current.ChipState(clock.UtcNow));
        // The queue is intact: an unexpected exception must not acknowledge or drop anything.
        Assert.Equal(2, source.GetOutboxDepth(StoreId));
        Assert.Empty(source.Acknowledged);

        await worker.TickAsync();
        Assert.Equal(2, state.Current.ConsecutiveFailures);

        // The backoff ladder progresses from the recorded failures (30s -> 1m). Before the fix the
        // bare catch never called RecordAttempt, so BackoffFor(1) = 30s was computed forever.
        Assert.Equal(TimeSpan.FromSeconds(30), HubReplicationWorker.BackoffFor(1));
        Assert.Equal(TimeSpan.FromMinutes(1), HubReplicationWorker.BackoffFor(state.Current.ConsecutiveFailures));
    }

    [Fact]
    public async Task AnUnexpectedSourceException_IsRecordedAsRetryableFailure()
    {
        var source = new ExplodingSource();
        var transport = new AcceptingTransport();
        var (worker, state, clock) = BuildWorker(source, transport);

        var result = await worker.TickAsync();

        Assert.True(result.Retryable);
        Assert.Equal("RETRY_REQUIRED", result.Status);
        Assert.Equal("InvalidOperationException", result.ErrorCode);
        Assert.Equal(1, state.Current.ConsecutiveFailures);
        Assert.Equal("OFFLINE", state.Current.ChipState(clock.UtcNow));
    }
}
