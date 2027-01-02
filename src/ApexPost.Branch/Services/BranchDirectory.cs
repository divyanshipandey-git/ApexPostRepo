using System.Text.Json;
using ApexPost.Branch.Data;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>
/// The ApexPost branches. They are read from the Couchbase meta collection; the first time (or when nothing is saved there) they are
/// read from the packaged file Resources/Raw/branches.json and saved in Couchbase, so the branch finder works from the database afterwards.
/// The API has no branch endpoint, so the packaged file is the only source to refresh from.
/// </summary>
public sealed class BranchDirectory(MetaRepository meta)
{
    private const string FileName = "branches.json";
    private IReadOnlyList<BranchOffice>? _branches;

    public async Task<IReadOnlyList<BranchOffice>> GetAllAsync()
    {
        if (_branches is not null)
        {
            return _branches;
        }

        if (meta.GetText(MetaRepository.BranchesJson) is { } saved && JsonSerializer.Deserialize<List<BranchOffice>>(saved) is { Count: > 0 } fromDatabase)
        {
            return _branches = fromDatabase;
        }

        await using var stream = await FileSystem.OpenAppPackageFileAsync(FileName);
        using var reader = new StreamReader(stream);
        var json = await reader.ReadToEndAsync();
        _branches = JsonSerializer.Deserialize<List<BranchOffice>>(json) ?? [];
        meta.SetText(MetaRepository.BranchesJson, json);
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
