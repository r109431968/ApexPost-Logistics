namespace ApexPost.Branch.Models;

/// <summary>
/// An ApexPost branch from Resources/Raw/branches.json (UC6). Named BranchOffice, not Branch, because ApexPost.Branch is the
/// app's namespace.
/// </summary>
public sealed class BranchOffice
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required string City { get; init; }

    public string Address { get; init; } = "";

    public double Latitude { get; init; }

    public double Longitude { get; init; }

    public string Phone { get; init; } = "";

    public string OpeningHours { get; init; } = "";

    public Location Position => new(Latitude, Longitude);
}

/// <summary>A branch with its distance from the device, for the sorted list.</summary>
public sealed class BranchDistance
{
    public BranchDistance(BranchOffice branch, double distanceMetres)
    {
        Branch = branch;
        DistanceMetres = distanceMetres;
    }

    public BranchOffice Branch { get; }

    /// <summary>Shown with the distance converter ("850 m", "2.4 km").</summary>
    public double DistanceMetres { get; }
}
