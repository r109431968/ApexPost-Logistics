using ApexPost.Courier.Offline.Abstractions;
using ApexPost.Courier.Offline.Domain;

namespace ApexPost.Courier.Offline.Sync;

public enum SyncStopReason
{
    /// <summary>Every pending scan was handled.</summary>
    Finished,

    /// <summary>The network or the server was not reachable. The rest stays Pending.</summary>
    Offline,

    /// <summary>The access token was refused. The rest stays Pending until the courier signs in again.</summary>
    SessionExpired,

    /// <summary>Another run was already going on, so this call did nothing.</summary>
    AlreadyRunning
}

/// <param name="Attempted">Scans that were sent.</param>
/// <param name="Synced">Scans the central system has now.</param>
/// <param name="Rejected">Scans the central system refused (now Failed).</param>
/// <param name="StillPending">Scans that are Pending after the run.</param>
/// <param name="Batches">Number of batches that were sent.</param>
/// <param name="StopReason">Why the run ended.</param>
/// <param name="Rejections">The refused scans, with the reasons.</param>
public sealed record SyncRunResult(
    int Attempted,
    int Synced,
    int Rejected,
    int StillPending,
    int Batches,
    SyncStopReason StopReason,
    IReadOnlyList<ScanOutcome> Rejections)
{
    public static SyncRunResult AlreadyRunning(int pending) =>
        new(0, 0, 0, pending, 0, SyncStopReason.AlreadyRunning, []);
}

/// <summary>
/// Part D outbox: sends the Pending scans oldest first in batches (20 by default) and updates syncStatus from the answer for each scan.
/// - Synced scans become Synced, refused scans become Failed.
/// - If the network or the server is not reachable, or the token is refused, the run stops and those scans stay Pending.
///   Offline is a normal state for a courier, not a failure of the scan.
/// - Only one run at a time: a second call while a run is going on returns <see cref="SyncStopReason.AlreadyRunning"/>.
/// </summary>
public sealed class BatchSyncService
{
    public const int DefaultBatchSize = 20;

    private readonly IScanRepository _repository;
    private readonly IScanBatchUploader _uploader;
    private readonly int _batchSize;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public BatchSyncService(IScanRepository repository, IScanBatchUploader uploader, int batchSize = DefaultBatchSize)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(uploader);
        ArgumentOutOfRangeException.ThrowIfLessThan(batchSize, 1);

        _repository = repository;
        _uploader = uploader;
        _batchSize = batchSize;
    }

    /// <summary>Raised after every run (not for AlreadyRunning). Can be raised on a background thread.</summary>
    public event EventHandler<SyncRunResult>? RunCompleted;

    public bool IsRunning => _gate.CurrentCount == 0;

    public async Task<SyncRunResult> SyncAsync(CancellationToken cancellationToken = default)
    {
        if (!await _gate.WaitAsync(0, cancellationToken).ConfigureAwait(false))
        {
            return SyncRunResult.AlreadyRunning(_repository.CountPending());
        }

        SyncRunResult result;
        try
        {
            result = await RunAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }

        RunCompleted?.Invoke(this, result);
        return result;
    }

    // Week 6 (A1, Sonar S3776): this method had a cognitive complexity of 22 (limit 10). It is now three small steps:
    // upload one batch safely, apply the answers to the local store, decide whether the run goes on. Same behaviour, same tests.
    private async Task<SyncRunResult> RunAsync(CancellationToken cancellationToken)
    {
        var pending = _repository.ListPending();   // oldest first
        var tally = new RunTally();
        var stop = SyncStopReason.Finished;

        foreach (var batch in pending.Chunk(_batchSize))
        {
            cancellationToken.ThrowIfCancellationRequested();
            tally.Batches++;
            tally.Attempted += batch.Length;

            var outcomes = await UploadSafelyAsync(batch, cancellationToken).ConfigureAwait(false);
            if (ApplyOutcomes(batch, outcomes, tally) is { } reason)
            {
                stop = reason;
                break;
            }
        }

        return new SyncRunResult(
            tally.Attempted, tally.Synced, tally.Rejections.Count, _repository.CountPending(), tally.Batches, stop, tally.Rejections);
    }

    /// <summary>The uploader should not throw. If it does, nothing is known about these scans, so they stay Pending (RetryLater).</summary>
    private async Task<IReadOnlyList<ScanOutcome>> UploadSafelyAsync(ShipmentScan[] batch, CancellationToken cancellationToken)
    {
        try
        {
            return await _uploader.UploadBatchAsync(batch, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return [.. batch.Select(scan => new ScanOutcome(scan.Id, ScanOutcomeKind.RetryLater, ex.Message))];
        }
    }

    /// <summary>
    /// Stores the server's answer for every scan of one batch. Returns why the run must stop after this batch, or null to go on.
    /// Unauthorized wins over RetryLater: nothing else can work before the courier signs in again.
    /// </summary>
    private SyncStopReason? ApplyOutcomes(ShipmentScan[] batch, IReadOnlyList<ScanOutcome> outcomes, RunTally tally)
    {
        var byId = outcomes.GroupBy(outcome => outcome.ScanId).ToDictionary(group => group.Key, group => group.First());
        var sawRetry = false;
        var sawUnauthorized = false;

        foreach (var scan in batch)
        {
            var outcome = byId.GetValueOrDefault(scan.Id) ?? new ScanOutcome(scan.Id, ScanOutcomeKind.RetryLater, "No answer for this scan.");
            Record(scan, outcome, tally);
            sawUnauthorized |= outcome.Kind == ScanOutcomeKind.Unauthorized;
            sawRetry |= outcome.Kind is not (ScanOutcomeKind.Synced or ScanOutcomeKind.Rejected or ScanOutcomeKind.Unauthorized);
        }

        if (sawUnauthorized)
            return SyncStopReason.SessionExpired;

        return sawRetry ? SyncStopReason.Offline : null;
    }

    /// <summary>Synced and Rejected change the local scan; Unauthorized and RetryLater leave it Pending.</summary>
    private void Record(ShipmentScan scan, ScanOutcome outcome, RunTally tally)
    {
        switch (outcome.Kind)
        {
            case ScanOutcomeKind.Synced when _repository.Update(scan.MarkSynced()):
                tally.Synced++;
                break;
            case ScanOutcomeKind.Rejected when _repository.Update(scan.MarkFailed()):
                tally.Rejections.Add(outcome);
                break;
            default:
                break;   // Unauthorized, RetryLater, or the scan was deleted meanwhile: nothing to store
        }
    }

    /// <summary>The counters of one sync run.</summary>
    private sealed class RunTally
    {
        public int Attempted { get; set; }
        public int Synced { get; set; }
        public int Batches { get; set; }
        public List<ScanOutcome> Rejections { get; } = [];
    }
}
