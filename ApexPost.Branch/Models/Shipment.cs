namespace ApexPost.Branch.Models;

/// <summary>
/// One shipment as the API returns it (GET /api/v2/shipments and /{trackingNumber}). Models only hold data: no rules here.
/// </summary>
public sealed class Shipment
{
    public required string TrackingNumber { get; init; }
    public double WeightKg { get; init; }
    public required string RecipientName { get; init; }
    public required string RecipientPhone { get; init; }
    public required string RecipientAddress { get; init; }
    public required string RecipientCity { get; init; }
    public ShipmentStatus Status { get; init; }
    public DateTimeOffset CreatedAtUtc { get; init; }
    public DateTimeOffset UpdatedAtUtc { get; init; }

    /// <summary>The most recent courier scan, or null when the shipment has not been scanned yet.</summary>
    public LatestScan? LatestScan { get; init; }

    public bool HasLatestScan => LatestScan is not null;
}

/// <summary>The short scan summary inside a shipment (type, place, time).</summary>
public sealed class LatestScan
{
    public ScanType? ScanType { get; init; }
    public required string Location { get; init; }
    public DateTimeOffset ScannedAtUtc { get; init; }
}
