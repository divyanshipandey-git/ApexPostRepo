using System.Text.Json;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>Reads the ApexPost branches from the packaged file Resources/Raw/branches.json.</summary>
public sealed class BranchDirectory
{
    private const string FileName = "branches.json";
    private IReadOnlyList<BranchOffice>? _branches;

    public async Task<IReadOnlyList<BranchOffice>> GetAllAsync()
    {
        if (_branches is not null)
        {
            return _branches;
        }

        await using var stream = await FileSystem.OpenAppPackageFileAsync(FileName);
        _branches = await JsonSerializer.DeserializeAsync<List<BranchOffice>>(stream) ?? [];
        return _branches;
    }

    /// <summary>The branches sorted by distance from the given position, nearest first.</summary>
    public async Task<IReadOnlyList<BranchDistance>> SortByDistanceAsync(double latitude, double longitude)
    {
        var from = new Location(latitude, longitude);
        var branches = await GetAllAsync();
        return branches
            .Select(branch => new BranchDistance(
                branch,
                Location.CalculateDistance(from, new Location(branch.Latitude, branch.Longitude), DistanceUnits.Kilometers) * 1000))
            .OrderBy(item => item.Metres)
            .ToList();
    }
}
