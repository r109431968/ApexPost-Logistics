namespace ApexPost.Branch.Models;

/// <summary>One page of the shipment list, with the paging numbers the API sends back.</summary>
public sealed class ShipmentPage
{
    public required IReadOnlyList<Shipment> Items { get; init; }
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }

    public int TotalPages => PageSize <= 0 ? 0 : (TotalCount + PageSize - 1) / PageSize;
    public bool HasPrevious => Page > 1;
    public bool HasNext => Page < TotalPages;
}

/// <summary>What the list asks for: GET /api/v2/shipments?status=&amp;city=&amp;page=&amp;pageSize= (the API allows 1-50 per page).</summary>
public sealed record ShipmentQuery(int Page = 1, int PageSize = 10, ShipmentStatus? Status = null, string? City = null);
