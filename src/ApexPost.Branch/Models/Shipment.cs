namespace ApexPost.Branch.Models;

/// <summary>A shipment as the screens show it. Same shape whether it comes from the API or from the in-memory sample data.</summary>
public sealed class Shipment
{
    public string TrackingNumber { get; init; } = string.Empty;
    public ShipmentStatus Status { get; init; }
    public double WeightKg { get; init; }
    public string RecipientName { get; init; } = string.Empty;
    public string RecipientPhone { get; init; } = string.Empty;
    public string RecipientAddress { get; init; } = string.Empty;
    public string RecipientCity { get; init; } = string.Empty;
    public string? RecipientPostalCode { get; init; }
    public string RecipientCountry { get; init; } = "US";
    public string? SpecialInstructions { get; init; }
    public double? DeclaredValue { get; init; }
    public double SurchargeAmount { get; init; }
    public DateTimeOffset CreatedAtUtc { get; init; }
    public DateTimeOffset? UpdatedAtUtc { get; init; }
    public DateTimeOffset? LastScanAtUtc { get; init; }
    public int ScanCount { get; init; }
    public string? LatestScanLocation { get; init; }

    /// <summary>"Springfield, US": one line for list rows.</summary>
    public string CityLine => $"{RecipientCity}, {RecipientCountry}";
}
