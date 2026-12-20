namespace ApexPost.Branch.Models;

/// <summary>
/// The API's shipment statuses in lifecycle order: the same names and numbers as <c>ApexPost.Client.ParcelStatus</c>.
/// Which change is allowed is decided by the API (409 otherwise), not by the app.
/// </summary>
public enum ShipmentStatus
{
    Created = 0,
    PickedUp = 1,
    InTransit = 2,
    OutForDelivery = 3,
    Delivered = 4,
    Failed = 5
}

/// <summary>The API's scan types (<c>ApexPost.Client.ParcelScanType</c>).</summary>
public enum ScanType
{
    Pickup = 0,
    InTransit = 1,
    Delivered = 2,
    Failed = 3
}
