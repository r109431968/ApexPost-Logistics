using System.Text.Json;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>
/// The ApexPost branches for UC6, read once from Resources/Raw/branches.json (shipped inside the app, read with
/// FileSystem.OpenAppPackageFileAsync). The API has no branches endpoint, so the list is part of the app.
/// </summary>
public sealed class BranchDirectory
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly IFileSystem _fileSystem;
    private IReadOnlyList<BranchOffice>? _branches;

    public BranchDirectory(IFileSystem fileSystem)
    {
        _fileSystem = fileSystem;
    }

    public async Task<IReadOnlyList<BranchOffice>> GetAllAsync()
    {
        if (_branches is not null)
            return _branches;
        await using var stream = await _fileSystem.OpenAppPackageFileAsync("branches.json");
        _branches = await JsonSerializer.DeserializeAsync<List<BranchOffice>>(stream, JsonOptions) ?? [];
        return _branches;
    }

    /// <summary>The branches sorted by distance from <paramref name="here"/> (Location.CalculateDistance, great-circle).</summary>
    public static IReadOnlyList<BranchDistance> SortByDistance(IEnumerable<BranchOffice> branches, Location here) => branches
        .Select(branch => new BranchDistance(branch, Location.CalculateDistance(here, branch.Position, DistanceUnits.Kilometers) * 1000))
        .OrderBy(item => item.DistanceMetres)
        .ToList();
}
