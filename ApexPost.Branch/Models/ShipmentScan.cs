namespace ApexPost.Branch.Models;

/// <summary>One courier scan in a shipment's history (GET /api/v2/shipments/{trackingNumber}/scans).</summary>
public sealed class ShipmentScan
{
    public required string ScanId { get; init; }
    public ScanType? ScanType { get; init; }
    public required string CourierId { get; init; }
    public required string Location { get; init; }
    public DateTimeOffset ScannedAtUtc { get; init; }
    public string? Notes { get; init; }
    public string? RecipientSignatureName { get; init; }

    public bool HasNotes => !string.IsNullOrWhiteSpace(Notes);
    public bool HasSignature => !string.IsNullOrWhiteSpace(RecipientSignatureName);
}
