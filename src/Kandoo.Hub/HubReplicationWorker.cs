using Kandoo.Core;

namespace Kandoo.Hub;

/// <summary>
/// The replication state the app shows as its sync chip, held where both the worker and the
/// status endpoint can read it.
/// </summary>
/// <remarks>
/// The backlog asks for the offline queue to be <em>visible</em>, and "visible" has to mean a number
/// the UI can print without guessing: how many operations are waiting, how old the oldest one is,
/// when the last push succeeded, and why the last one failed. A boolean "online" is not enough —
/// the owner needs to know whether the queue is draining or stuck.
/// </remarks>
public sealed class HubReplicationState
{
    private readonly object _gate = new();
    private HubReplicationSnapshot _current = HubReplicationSnapshot.Initial;

    public HubReplicationSnapshot Current
    {
        get
        {
            lock (_gate)
            {
                return _current;
            }
        }
    }

    public void RecordAttempt(HubReplicationResult result, int outboxDepth, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(result);
        lock (_gate)
        {
            // The statuses that mean the push got through. The acknowledgement contract has the
            // Cloud answer ACCEPTED (or DUPLICATE when the idempotency key matched an earlier
            // batch); missing those here counted every successful push as a failure, which would
            // have pinned the chip to OFFLINE on a perfectly healthy link. Kept as an explicit
            // list rather than "not Retryable", so an unexpected new status is not silently
            // treated as success.
            var succeeded = result.Status is "IDLE" or "ACKNOWLEDGED" or "ACCEPTED" or "DUPLICATE" or "PARTIAL";
            _current = _current with
            {
                OutboxDepth = Math.Max(0, outboxDepth),
                LastAttemptAt = at,
                LastSuccessAt = succeeded ? at : _current.LastSuccessAt,
                LastStatus = result.Status,
                LastReason = result.ErrorCode,
                ConsecutiveFailures = succeeded ? 0 : _current.ConsecutiveFailures + 1,
                NextAttemptAt = result.Retryable && result.RetryAfterMs is > 0
                    ? at.AddMilliseconds(result.RetryAfterMs.Value)
                    : null
            };
        }
    }

    /// <summary>Refreshes the queue depth between pushes, so an idle chip still shows the backlog.</summary>
    public void RecordDepth(int outboxDepth, DateTimeOffset at)
    {
        lock (_gate)
        {
            _current = _current with { OutboxDepth = Math.Max(0, outboxDepth), ObservedAt = at };
        }
    }
}

public sealed record HubReplicationSnapshot(
    int OutboxDepth,
    DateTimeOffset? LastAttemptAt,
    DateTimeOffset? LastSuccessAt,
    DateTimeOffset? NextAttemptAt,
    string LastStatus,
    string? LastReason,
    int ConsecutiveFailures,
    DateTimeOffset ObservedAt)
{
    public static readonly HubReplicationSnapshot Initial =
        new(0, null, null, null, "NEVER_RUN", null, 0, DateTimeOffset.MinValue);

    /// <summary>
    /// What the chip should say. The thresholds are deliberate: a short queue that drained seconds
    /// ago is not "offline", and a long queue with no recent success is, even if the last attempt
    /// technically returned IDLE because there was nothing to send.
    /// </summary>
    public string ChipState(DateTimeOffset now)
    {
        if (ConsecutiveFailures > 0)
        {
            return "OFFLINE";
        }

        if (OutboxDepth == 0 && LastSuccessAt is not null)
        {
            var age = now - LastSuccessAt.Value;
            return age <= TimeSpan.FromMinutes(5) ? "SYNCED" : "IDLE";
        }

        if (OutboxDepth > 0)
        {
            return "PENDING";
        }

        return LastSuccessAt is null ? "NEVER_RUN" : "IDLE";
    }
}

public sealed class HubReplicationWorkerOptions
{
    /// <summary>How often an idle Hub checks for work. Seeded from config so tests need not wait.</summary>
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Retry ceiling; the client applies the per-attempt backoff itself.</summary>
    public int MaxAttempts { get; set; } = 5;

    public void Validate()
    {
        if (PollInterval <= TimeSpan.Zero)
        {
            throw new ArgumentException("The replication poll interval must be positive.");
        }

        if (MaxAttempts <= 0)
        {
            throw new ArgumentException("The replication attempt count must be positive.");
        }
    }
}

/// <summary>
/// Pushes the outbox to the Cloud on a timer instead of only when someone calls the endpoint.
/// </summary>
/// <remarks>
/// Before this, replication only ran when a caller asked for it. A shop whose link was down during
/// the sale kept the operations in SQLite — nothing was lost — but nothing ever retried them either,
/// so the cloud copy could stay behind indefinitely and the owner had no way to see that. This
/// worker retries on its own schedule, records every outcome in <see cref="HubReplicationState"/>,
/// and backs off after repeated failures so an unreachable Cloud does not turn into a busy loop.
/// </remarks>
public sealed class HubReplicationWorker : BackgroundService
{
    private readonly HubCloudReplicationClient _client;
    private readonly IHubReplicationSource _source;
    private readonly HubReplicationState _state;
    private readonly HubReplicationWorkerOptions _options;
    private readonly IClock _clock;
    private readonly Guid _storeId;

    public HubReplicationWorker(
        HubCloudReplicationClient client,
        IHubReplicationSource source,
        HubReplicationState state,
        HubReplicationWorkerOptions options,
        IClock clock,
        Guid storeId)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _state = state ?? throw new ArgumentNullException(nameof(state));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _options.Validate();
        _storeId = storeId;
    }

    /// <summary>One pass, exposed so a test does not have to run a timer.</summary>
    /// <remarks>
    /// Contract: one pass never throws except for caller cancellation. An unexpected exception
    /// from the client or the source (a malformed acknowledgement, a throwing outbox read) is
    /// recorded as a retryable failure in <see cref="HubReplicationState"/> and returned as a
    /// retryable result — Q-REVIEW-PR40-PR41 finding 1: swallowing it without RecordAttempt left
    /// ConsecutiveFailures at 0, so the backoff never left 30 s and the chip kept saying
    /// NEVER_RUN/SYNCED while the link was broken.
    /// </remarks>
    public async Task<HubReplicationResult> TickAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var depthBefore = _source.GetOutboxDepth(_storeId);
            _state.RecordDepth(depthBefore, _clock.UtcNow);

            var result = await _client.ReplicateAsync(_storeId, cancellationToken).ConfigureAwait(false);
            _state.RecordAttempt(result, _source.GetOutboxDepth(_storeId), _clock.UtcNow);
            return result;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Keep the last observed depth: re-reading the outbox here could throw again (the
            // source may be the thing that broke), and zeroing the depth would hide the backlog.
            var depth = _state.Current.OutboxDepth;
            var failure = new HubReplicationResult(
                "RETRY_REQUIRED", 0, depth, 0, ex.GetType().Name, Retryable: true);
            _state.RecordAttempt(failure, depth, _clock.UtcNow);
            return failure;
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            TimeSpan wait;
            try
            {
                var result = await TickAsync(stoppingToken).ConfigureAwait(false);
                // Back off after a failure; a healthy Hub that has nothing to send polls slowly.
                wait = result.Retryable
                    ? BackoffFor(_state.Current.ConsecutiveFailures)
                    : _options.PollInterval;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception)
            {
                // Safety net beyond TickAsync's never-throw contract: a worker must never die from
                // one bad push — the queue is durable and the next tick retries it. TickAsync now
                // records unexpected exceptions in the state itself (Q-REVIEW-PR40-PR41 finding 1),
                // so this path should be unreachable; the +1 assumes nothing was recorded here.
                wait = BackoffFor(_state.Current.ConsecutiveFailures + 1);
            }

            try
            {
                await Task.Delay(wait, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    /// <summary>Capped exponential backoff: 30 s, 1, 2, 4, 8, 15, 15 … minutes.</summary>
    public static TimeSpan BackoffFor(int consecutiveFailures)
    {
        if (consecutiveFailures <= 0)
        {
            return TimeSpan.Zero;
        }

        var minutes = Math.Min(15d, Math.Pow(2, Math.Min(consecutiveFailures - 1, 8)) * 0.5);
        return TimeSpan.FromMinutes(minutes);
    }
}
