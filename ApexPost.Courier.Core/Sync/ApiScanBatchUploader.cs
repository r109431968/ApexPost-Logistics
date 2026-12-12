using ApexPost.Courier.Core.Api;
using ApexPost.Courier.Offline.Domain;
using ApexPost.Courier.Offline.Sync;

namespace ApexPost.Courier.Core.Sync;

/// <summary>
/// Sends a batch of scans to ApexPost.Api and says what happened to each scan.
/// The API takes the scans of one shipment per request, so a batch (up to 20 scans) is split by tracking number and courier.
/// What each answer means for a scan:
/// - 200: the scans that are not in "rejected" are Synced (newly stored or already there = duplicate, both are fine);
///   the rejected ones are Rejected.
/// - 400, 403, 404, 409: a decision about the data. Sending it again gives the same answer, so the scans are Rejected.
/// - 401: the token is no longer good. The scans stay Pending (Unauthorized).
/// - offline, timeout, circuit open, 5xx, 429: no decision. The scans stay Pending (RetryLater) and the rest of the batch is not tried.
/// </summary>
public sealed class ApiScanBatchUploader(ApexApiClient api) : IScanBatchUploader
{
    public async Task<IReadOnlyList<ScanOutcome>> UploadBatchAsync(IReadOnlyList<ShipmentScan> batch, CancellationToken cancellationToken = default)
    {
        var outcomes = new List<ScanOutcome>(batch.Count);
        ScanOutcome? stopOutcome = null;   // set when the rest of the batch must not be tried

        foreach (var group in batch.GroupBy(scan => (scan.TrackingNumber, scan.CourierId)))
        {
            if (stopOutcome is not null)
            {
                outcomes.AddRange(group.Select(scan => stopOutcome with { ScanId = scan.Id }));
                continue;
            }

            var result = await api.UploadScansAsync(
                group.Key.TrackingNumber, group.Key.CourierId, group.Select(ToDto).ToList(), cancellationToken).ConfigureAwait(false);

            stopOutcome = result.IsSuccess ? null : StopOutcomeFor(result.Error!);
            outcomes.AddRange(OutcomesFor(group, result, stopOutcome));
        }

        return outcomes;
    }

    // Week 6 (A1, Sonar S3776): complexity 14 -> 3 + 3 + 3. "What happened to these scans?" and "must the batch stop?"
    // are now separate methods; the rules in the class comment did not change.

    /// <summary>The outcome of every scan of one group (one shipment, one courier).</summary>
    private static IEnumerable<ScanOutcome> OutcomesFor(
        IEnumerable<ShipmentScan> group, ApiResult<ScanUploadResponseDto> result, ScanOutcome? stopOutcome)
    {
        if (result.IsSuccess)
        {
            var rejected = result.Value!.Rejected.ToDictionary(item => item.ScanId, item => item.Reason);
            return group.Select(scan => rejected.TryGetValue(scan.Id, out var reason)
                ? new ScanOutcome(scan.Id, ScanOutcomeKind.Rejected, reason)
                : new ScanOutcome(scan.Id, ScanOutcomeKind.Synced)).ToList();
        }

        if (stopOutcome is { } stop)
            return group.Select(scan => stop with { ScanId = scan.Id }).ToList();

        var message = result.Error!.Message;
        return group.Select(scan => new ScanOutcome(scan.Id, ScanOutcomeKind.Rejected, message)).ToList();
    }

    /// <summary>
    /// 401 and "no decision" failures (offline, timeout, circuit open, 5xx, 429, unexpected) stop the batch;
    /// a decision about the data (400, 403, 404, 409) only rejects this group. Null = go on with the next group.
    /// </summary>
    private static ScanOutcome? StopOutcomeFor(ApiError error)
    {
        if (error.Kind == ApiFailureKind.Unauthorized)
            return new ScanOutcome("", ScanOutcomeKind.Unauthorized, "Sign in again.");

        return error.IsTransient || error.Kind == ApiFailureKind.Unexpected
            ? new ScanOutcome("", ScanOutcomeKind.RetryLater, error.Message)
            : null;
    }

    private static ScanItemDto ToDto(ShipmentScan scan) => new(
        scan.Id,
        scan.ScanType.ToString(),
        scan.Location,
        scan.ScannedAtUtc,
        scan.Notes,
        scan.RecipientSignatureName);
}
