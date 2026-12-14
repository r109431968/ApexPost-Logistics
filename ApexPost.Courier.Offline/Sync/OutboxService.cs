using ApexPost.Courier.Offline.Abstractions;
using ApexPost.Courier.Offline.Domain;

namespace ApexPost.Courier.Offline.Sync;

/// <summary>Result of one outbox run.</summary>
public sealed record OutboxResult(int Attempted, int Synced, int Failed);

/// <summary>
/// The outbox: it reads the Pending scans from the local store, hands each one to the uploader,
/// and marks it Synced (accepted) or Failed (rejected, or the upload threw). Only this class changes syncStatus.
/// An <see cref="UploadUnavailableException"/> (no network, server down) is not a failure of the scan: the run stops
/// and the scan stays Pending.
/// </summary>
public sealed class OutboxService
{
    private readonly IScanRepository _repository;
    private readonly IShipmentUploader _uploader;

    public OutboxService(IScanRepository repository, IShipmentUploader uploader)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(uploader);
        _repository = repository;
        _uploader = uploader;
    }

    public async Task<OutboxResult> ProcessPendingAsync(CancellationToken cancellationToken = default)
    {
        var pending = _repository.ListPending();
        var recorded = 0;
        var synced = 0;

        // Week 6 (A1, Sonar S3776): complexity 14 -> 9. The try/catch around one upload moved to TryUploadAsync.
        foreach (var scan in pending)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var attempt = await TryUploadAsync(scan, cancellationToken).ConfigureAwait(false);
            if (attempt == UploadAttempt.Unavailable)
            {
                break;   // the network or the server is not there: the scan stays Pending and the next run tries again
            }

            var accepted = attempt == UploadAttempt.Accepted;
            if (!_repository.Update(accepted ? scan.MarkSynced() : scan.MarkFailed()))
            {
                continue;   // the scan was deleted while the upload was running
            }

            recorded++;
            if (accepted)
            {
                synced++;
            }
        }

        return new OutboxResult(pending.Count, synced, recorded - synced);
    }

    private enum UploadAttempt
    {
        Accepted,
        Rejected,
        Unavailable
    }

    private async Task<UploadAttempt> TryUploadAsync(ShipmentScan scan, CancellationToken cancellationToken)
    {
        try
        {
            return await _uploader.UploadAsync(scan, cancellationToken).ConfigureAwait(false)
                ? UploadAttempt.Accepted
                : UploadAttempt.Rejected;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (UploadUnavailableException)
        {
            return UploadAttempt.Unavailable;
        }
        catch (Exception)
        {
            return UploadAttempt.Rejected;   // one bad upload must not stop the other scans
        }
    }
}
