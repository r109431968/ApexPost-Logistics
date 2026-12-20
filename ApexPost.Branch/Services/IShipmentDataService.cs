using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>
/// Everything the app reads from and writes to the back end. Two implementations return the same shapes:
/// <see cref="InMemoryShipmentDataService"/> (Week 7, sample data) and ApiShipmentDataService (Week 8, the live API through the
/// Week 4 typed client). Only ViewModels use this interface; pages never call it.
/// Every method throws <see cref="DataServiceException"/> for an answer that is not a success.
/// </summary>
public interface IShipmentDataService
{
    /// <summary>Where the data comes from, shown on the Settings page (for example the API address).</summary>
    string SourceDescription { get; }

    /// <summary>POST /api/v2/auth/token. Returns the user and the JWT; it does not start the session.</summary>
    Task<UserSession> SignInAsync(string userName, string password, CancellationToken cancellationToken = default);

    /// <summary>GET /api/v2/shipments?status=&amp;city=&amp;page=&amp;pageSize=</summary>
    Task<ShipmentPage> GetShipmentsAsync(ShipmentQuery query, CancellationToken cancellationToken = default);

    /// <summary>The number of shipments, optionally in one status (the list's TotalCount with a page size of 1).</summary>
    Task<int> CountShipmentsAsync(ShipmentStatus? status = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Shipments created today (local time). The API has no date filter, so this reads the list pages and counts
    /// CreatedAtUtc; recorded in MAUI-DESIGN.md as an API limitation.
    /// </summary>
    Task<int> CountCreatedTodayAsync(CancellationToken cancellationToken = default);

    /// <summary>GET /api/v2/shipments/{trackingNumber}</summary>
    Task<Shipment> GetShipmentAsync(string trackingNumber, CancellationToken cancellationToken = default);

    /// <summary>GET /api/v2/shipments/{trackingNumber}/scans (a courier sees only their own scans).</summary>
    Task<IReadOnlyList<ShipmentScan>> GetScansAsync(string trackingNumber, CancellationToken cancellationToken = default);

    /// <summary>POST /api/v2/shipments (Admin).</summary>
    Task<Shipment> CreateShipmentAsync(ShipmentDraft draft, CancellationToken cancellationToken = default);

    /// <summary>PUT /api/v2/shipments/{trackingNumber} (Admin): weight and recipient details.</summary>
    Task<Shipment> UpdateShipmentAsync(string trackingNumber, ShipmentDraft draft, CancellationToken cancellationToken = default);

    /// <summary>PATCH /api/v2/shipments/{trackingNumber}/status (Courier or Admin).</summary>
    Task<Shipment> ChangeStatusAsync(string trackingNumber, ShipmentStatus status, CancellationToken cancellationToken = default);

    /// <summary>DELETE /api/v2/shipments/{trackingNumber} (Admin).</summary>
    Task DeleteShipmentAsync(string trackingNumber, CancellationToken cancellationToken = default);
}
