namespace ApexPost.Branch.Models;

public enum CsvRowState
{
    Valid,
    Invalid,
    Importing,
    Imported,
    Failed,
    Skipped,
}

/// <summary>One data line of the imported file as read, before it becomes a shipment.</summary>
public sealed record CsvRecord(
    int LineNumber,
    string TrackingNumber,
    string WeightKg,
    string RecipientName,
    string RecipientPhone,
    string RecipientAddress,
    string RecipientCity,
    string RecipientPostalCode,
    string RecipientCountry,
    string SpecialInstructions,
    string DeclaredValue);
