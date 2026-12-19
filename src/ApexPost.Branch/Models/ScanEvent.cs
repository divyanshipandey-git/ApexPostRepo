namespace ApexPost.Branch.Models;

/// <summary>One entry of a shipment's scan history.</summary>
public sealed class ScanEvent
{
    public string ScanId { get; init; } = string.Empty;
    public string ScanType { get; init; } = string.Empty;
    public string CourierId { get; init; } = string.Empty;
    public string Location { get; init; } = string.Empty;
    public DateTimeOffset ScannedAtUtc { get; init; }
    public string? Notes { get; init; }
    public string? RecipientSignature { get; init; }

    /// <summary>"Pickup at Depot 1": the headline of a history row.</summary>
    public string Headline => $"{ScanType} at {Location}";
}
