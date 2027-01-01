using System.Text.Json.Serialization;

namespace ApexPost.Branch.Models;

/// <summary>One ApexPost branch from Resources/Raw/branches.json.</summary>
public sealed class BranchOffice
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    /// <summary>The short code used in the Firebase topic "branch-&lt;code&gt;": the city in lower case, for example "derby".</summary>
    [JsonIgnore]
    public string Code => City.Trim().ToLowerInvariant().Replace(' ', '-');

    [JsonPropertyName("city")]
    public string City { get; set; } = string.Empty;

    [JsonPropertyName("latitude")]
    public double Latitude { get; set; }

    [JsonPropertyName("longitude")]
    public double Longitude { get; set; }

    [JsonPropertyName("address")]
    public string Address { get; set; } = string.Empty;

    [JsonPropertyName("phone")]
    public string Phone { get; set; } = string.Empty;

    [JsonPropertyName("hours")]
    public string Hours { get; set; } = string.Empty;
}

/// <summary>A branch and how far it is from the current position, in metres.</summary>
public sealed record BranchDistance(BranchOffice Branch, double Metres)
{
    public string Name => Branch.Name;

    public string City => Branch.City;

    public GeoPoint Point => new(Branch.Latitude, Branch.Longitude);
}
