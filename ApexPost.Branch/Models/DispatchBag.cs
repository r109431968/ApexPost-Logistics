namespace ApexPost.Branch.Models;

/// <summary>
/// A dispatch bag (UC3): the shipments scanned into one bag, and the scans that were refused. When the bag is closed the whole
/// object goes to the bag summary page through ShellNavigationQueryParameters (it exists only on the device, so there is no
/// ID the summary could reload from the API; decision D6).
/// </summary>
public sealed class DispatchBag
{
    public required string Id { get; init; }

    /// <summary>The bag limit when the bag was started (Settings; decision D7).</summary>
    public int Limit { get; init; }

    public DateTimeOffset StartedAt { get; init; }

    public DateTimeOffset? ClosedAt { get; set; }

    public List<BagItem> Items { get; } = [];

    public List<RejectedScan> Rejected { get; } = [];

    public bool IsFull => Items.Count >= Limit;

    public bool Contains(string trackingNumber) =>
        Items.Any(item => string.Equals(item.TrackingNumber, trackingNumber, StringComparison.OrdinalIgnoreCase));

    public int DuplicatesRejected => Rejected.Count(scan => scan.Reason == RejectReason.Duplicate);

    public int UnknownRejected => Rejected.Count(scan => scan.Reason == RejectReason.Unknown);

    public double TotalWeightKg => Items.Sum(item => item.WeightKg);

    public TimeSpan Duration => (ClosedAt ?? DateTimeOffset.Now) - StartedAt;

    public static DispatchBag Start(int limit) => new()
    {
        Id = $"BAG-{DateTime.Now:yyyyMMdd-HHmmss}",
        Limit = limit,
        StartedAt = DateTimeOffset.Now
    };
}

/// <summary>A shipment accepted into the bag (checked against the API).</summary>
public sealed record BagItem(string TrackingNumber, string RecipientCity, double WeightKg, DateTimeOffset ScannedAt);

public enum RejectReason
{
    /// <summary>Already in this bag.</summary>
    Duplicate,

    /// <summary>The API does not know this tracking number (404).</summary>
    Unknown,

    /// <summary>The bag has reached its limit.</summary>
    BagFull,

    /// <summary>Not an ApexPost tracking number (APX- and 8 digits).</summary>
    NotATrackingNumber
}

/// <summary>A refused scan, kept so the user sees why.</summary>
public sealed record RejectedScan(string Value, RejectReason Reason, DateTimeOffset ScannedAt)
{
    public string ReasonText => Reason switch
    {
        RejectReason.Duplicate => "Already in the bag",
        RejectReason.Unknown => "Unknown shipment",
        RejectReason.BagFull => "Bag is full",
        _ => "Not an ApexPost tracking number"
    };
}
