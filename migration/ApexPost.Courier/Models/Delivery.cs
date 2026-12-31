using System.Text.Json.Serialization;

namespace ApexPost.Courier.Models;

/// <summary>
/// One of today's deliveries, as stored in Resources/Raw/deliveries.json.
/// Newtonsoft's [JsonProperty("camelCase")] attributes are gone: System.Text.Json with web defaults reads camelCase names.
/// It is now an immutable record: "Mark as delivered" makes a copy with the new status (<c>with { Status = ... }</c>), which also
/// lets the list replace the row, as the legacy code did by hand.
/// </summary>
public sealed record Delivery
{
    public required string TrackingNumber { get; init; }

    public required string RecipientName { get; init; }

    public string Address { get; init; } = "";

    public string City { get; init; } = "";

    public double WeightKg { get; init; }

    public string Status { get; init; } = DeliveryStatus.OutForDelivery;

    public DateTime DueBy { get; init; }

    [JsonIgnore]
    public bool IsDelivered => Status == DeliveryStatus.Delivered;
}

/// <summary>The status strings used in deliveries.json (they were string literals spread over the legacy code).</summary>
public static class DeliveryStatus
{
    public const string OutForDelivery = "OutForDelivery";
    public const string Delivered = "Delivered";
    public const string Failed = "Failed";
}
