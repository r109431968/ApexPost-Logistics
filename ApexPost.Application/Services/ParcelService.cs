using System.Diagnostics;
using ApexPost.Application.Abstractions;
using ApexPost.Application.Diagnostics;
using ApexPost.Application.Exceptions;
using ApexPost.Application.Parcels;
using ApexPost.Domain.Parcels;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace ApexPost.Application.Services;

/// <summary>
/// All parcel business rules live here, so the controllers stay thin and every version of the API behaves the same.
/// One use case = one SaveChanges.
/// The logger is optional so the unit tests can build the service without one; the API always injects it.
/// </summary>
public sealed class ParcelService(
    IParcelRepository parcels, IUnitOfWork unitOfWork, IClock clock, ILogger<ParcelService>? logger = null) : IParcelService
{
    private readonly ILogger _logger = logger ?? NullLogger<ParcelService>.Instance;

    // A phone clock can be a few minutes ahead of the server. Anything further in the future is rejected.
    private static readonly TimeSpan ClockSkew = TimeSpan.FromMinutes(5);

    public Task<ParcelPage> ListAsync(ParcelFilter filter, CancellationToken cancellationToken) =>
        parcels.ListAsync(filter, cancellationToken);

    public async Task<ParcelSummary> GetAsync(string trackingNumber, CancellationToken cancellationToken) =>
        await parcels.FindAsync(trackingNumber, cancellationToken)
            ?? throw new NotFoundException("Shipment", trackingNumber);

    public async Task<ParcelSummary> CreateAsync(NewParcel parcel, CancellationToken cancellationToken)
    {
        if (await parcels.ExistsAsync(parcel.TrackingNumber, cancellationToken))
            throw new ParcelConflictException($"A shipment with tracking number '{parcel.TrackingNumber}' already exists.");

        var clean = Clean(parcel);
        await parcels.AddAsync(clean, clock.UtcNow, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        _logger.ShipmentCreated(clean.TrackingNumber, clean.RecipientName, clean.RecipientPhone, clean.RecipientCity);

        return await GetAsync(parcel.TrackingNumber, cancellationToken);
    }

    public async Task<ParcelSummary> ReplaceAsync(string trackingNumber, ParcelEdits edits, CancellationToken cancellationToken)
    {
        var current = await GetAsync(trackingNumber, cancellationToken);
        if (ParcelTransitions.IsFinal(current.Status))
            throw new ParcelConflictException($"Shipment '{trackingNumber}' is {current.Status} and can no longer be edited.");

        await parcels.ReplaceDetailsAsync(trackingNumber, Clean(edits), clock.UtcNow, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return await GetAsync(trackingNumber, cancellationToken);
    }

    public async Task<ParcelSummary> ChangeStatusAsync(string trackingNumber, ParcelStatus status, CancellationToken cancellationToken)
    {
        var current = await GetAsync(trackingNumber, cancellationToken);
        if (!ParcelTransitions.CanMove(current.Status, status))
            throw new ParcelConflictException($"A shipment cannot move from {current.Status} to {status}.");

        await parcels.SetStatusAsync(trackingNumber, current.Status, status, clock.UtcNow, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return await GetAsync(trackingNumber, cancellationToken);
    }

    public async Task DeleteAsync(string trackingNumber, CancellationToken cancellationToken)
    {
        var current = await GetAsync(trackingNumber, cancellationToken);
        if (current.Status != ParcelStatus.Created)
            throw new ParcelConflictException($"Only a shipment in status Created can be deleted, but '{trackingNumber}' is {current.Status}.");

        await parcels.DeleteAsync(trackingNumber, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ParcelScanSummary>> ScansAsync(string trackingNumber, CancellationToken cancellationToken)
    {
        if (!await parcels.ExistsAsync(trackingNumber, cancellationToken))
            throw new NotFoundException("Shipment", trackingNumber);

        return await parcels.ScansAsync(trackingNumber, cancellationToken);
    }

    /// <summary>
    /// Idempotent bulk upload. Every scan carries the id it got on the courier's phone, and that id is the primary key
    /// of the scan table. Sending the same batch twice (a retry after a dropped connection) therefore stores nothing new:
    /// the second answer just reports the scans as duplicatesSkipped.
    /// </summary>
    public async Task<ScanUploadResult> UploadScansAsync(
        string trackingNumber, string courierId, IReadOnlyList<ScanInput> scans, CancellationToken cancellationToken)
    {
        // Custom span (Week 6, A5): one span for the whole use case, child of the HTTP request span, parent of the SQL spans.
        using var activity = ApexPostTelemetry.ActivitySource.StartActivity("ApexPost.UploadScans");
        activity?.SetTag("apexpost.tracking_number", trackingNumber);
        activity?.SetTag("apexpost.courier_id", courierId);
        activity?.SetTag("apexpost.scans.received", scans.Count);

        var parcel = await GetAsync(trackingNumber, cancellationToken);
        var now = clock.UtcNow;

        var alreadyStored = await parcels.ExistingScanIdsAsync(scans.Select(scan => scan.ScanId).Distinct().ToList(), cancellationToken);
        var seenInThisBatch = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var accepted = new List<ScanInput>();
        var rejected = new List<ScanRejection>();
        var duplicates = 0;
        var status = parcel.Status;

        // Week 6 (A1, Sonar S3776): complexity 13 -> 7. The rejection rules and the saving moved into two small methods below.
        foreach (var scan in scans.OrderBy(scan => scan.ScannedAtUtc))
        {
            if (alreadyStored.Contains(scan.ScanId) || !seenInThisBatch.Add(scan.ScanId))
            {
                duplicates++;
                continue;
            }

            if (RejectionReason(scan, status, now) is { } reason)
            {
                rejected.Add(new ScanRejection(scan.ScanId, reason));
                continue;
            }

            accepted.Add(scan);

            if (ParcelTransitions.StatusAfterScan(status, scan.ScanType) is { } next)
                status = next;
        }

        await SaveAcceptedAsync(trackingNumber, courierId, accepted, parcel.Status, status, now, cancellationToken);

        var result = new ScanUploadResult(accepted.Count, duplicates, rejected);
        RecordUpload(activity, trackingNumber, courierId, scans.Count, result);
        return result;
    }

    /// <summary>Why a scan that is not a duplicate is refused, or null when it is accepted.</summary>
    private static string? RejectionReason(ScanInput scan, ParcelStatus status, DateTimeOffset now)
    {
        if (scan.ScannedAtUtc > now + ClockSkew)
            return "The scan time is in the future.";

        if (ParcelTransitions.IsFinal(status))
            return $"The shipment is already {status}, so no more scans are accepted.";

        return null;
    }

    /// <summary>One SaveChanges for the accepted scans and, when they moved the shipment on, its new status.</summary>
    private async Task SaveAcceptedAsync(
        string trackingNumber, string courierId, List<ScanInput> accepted, ParcelStatus before, ParcelStatus after,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (accepted.Count == 0)
            return;

        await parcels.AddScansAsync(trackingNumber, courierId, accepted, now, cancellationToken);

        if (after != before)
            await parcels.SetStatusAsync(trackingNumber, before, after, now, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Span tags, the two custom metrics and one structured log line for a finished upload batch.</summary>
    private void RecordUpload(Activity? activity, string trackingNumber, string courierId, int received, ScanUploadResult result)
    {
        activity?.SetTag("apexpost.scans.accepted", result.Accepted);
        activity?.SetTag("apexpost.scans.duplicates", result.DuplicatesSkipped);
        activity?.SetTag("apexpost.scans.rejected", result.Rejected.Count);

        ApexPostTelemetry.ScansUploaded.Add(result.Accepted, new KeyValuePair<string, object?>("outcome", "accepted"));
        ApexPostTelemetry.ScansUploaded.Add(result.DuplicatesSkipped, new KeyValuePair<string, object?>("outcome", "duplicate"));
        ApexPostTelemetry.ScansUploaded.Add(result.Rejected.Count, new KeyValuePair<string, object?>("outcome", "rejected"));
        ApexPostTelemetry.ScansPerBatch.Record(result.Accepted);

        if (result.Rejected.Count > 0)
            _logger.ScanBatchWithRejections(trackingNumber, courierId, received, result.Accepted, result.DuplicatesSkipped, result.Rejected.Count);
        else
            _logger.ScanBatchStored(trackingNumber, courierId, received, result.Accepted, result.DuplicatesSkipped, result.Rejected.Count);
    }

    private static NewParcel Clean(NewParcel parcel) => parcel with
    {
        TrackingNumber = parcel.TrackingNumber.Trim().ToUpperInvariant(),
        RecipientName = parcel.RecipientName.Trim(),
        RecipientPhone = parcel.RecipientPhone.Trim(),
        RecipientAddress = parcel.RecipientAddress.Trim(),
        RecipientCity = parcel.RecipientCity.Trim()
    };

    private static ParcelEdits Clean(ParcelEdits edits) => edits with
    {
        RecipientName = edits.RecipientName.Trim(),
        RecipientPhone = edits.RecipientPhone.Trim(),
        RecipientAddress = edits.RecipientAddress.Trim(),
        RecipientCity = edits.RecipientCity.Trim()
    };
}
