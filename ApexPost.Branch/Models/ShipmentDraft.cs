namespace ApexPost.Branch.Models;

/// <summary>
/// What the create and edit forms send (POST and PUT /api/v2/shipments). The tracking number is only used when creating.
/// The field names match the API's validation keys, so a 400 error can be shown next to the right field.
/// </summary>
public sealed class ShipmentDraft
{
    public string TrackingNumber { get; init; } = "";
    public double WeightKg { get; init; }
    public string RecipientName { get; init; } = "";
    public string RecipientPhone { get; init; } = "";
    public string RecipientAddress { get; init; } = "";
    public string RecipientCity { get; init; } = "";
}

/// <summary>The API's field names, used as keys for validation messages.</summary>
public static class ShipmentFields
{
    public const string TrackingNumber = nameof(ShipmentDraft.TrackingNumber);
    public const string WeightKg = nameof(ShipmentDraft.WeightKg);
    public const string RecipientName = nameof(ShipmentDraft.RecipientName);
    public const string RecipientPhone = nameof(ShipmentDraft.RecipientPhone);
    public const string RecipientAddress = nameof(ShipmentDraft.RecipientAddress);
    public const string RecipientCity = nameof(ShipmentDraft.RecipientCity);
    public const string Status = "Status";
}
