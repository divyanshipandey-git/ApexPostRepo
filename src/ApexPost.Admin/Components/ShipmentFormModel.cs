using System.ComponentModel.DataAnnotations;
using ApexPost.Client;

namespace ApexPost.Admin.Components;

/// <summary>
/// Form model for create/edit. Only presence is checked here; format and range rules are owned by the API and its
/// ProblemDetails answers are shown next to the fields, so the panel never duplicates (and drifts from) business rules.
/// </summary>
public sealed class ShipmentFormModel
{
    [Required(ErrorMessage = "Tracking number is required.")] public string? TrackingNumber { get; set; }
    [Required(ErrorMessage = "Weight is required.")] public double? WeightKg { get; set; }
    [Required(ErrorMessage = "Recipient name is required.")] public string? RecipientName { get; set; }
    [Required(ErrorMessage = "Phone is required.")] public string? RecipientPhone { get; set; }
    [Required(ErrorMessage = "Address is required.")] public string? RecipientAddress { get; set; }
    [Required(ErrorMessage = "City is required.")] public string? RecipientCity { get; set; }
    public string? RecipientPostalCode { get; set; }
    public string? RecipientCountry { get; set; }
    public string? SpecialInstructions { get; set; }
    public double? DeclaredValue { get; set; }

    public static ShipmentFormModel From(V2ShipmentDetail s) => new()
    {
        TrackingNumber = s.TrackingNumber,
        WeightKg = s.WeightKg,
        RecipientName = s.Recipient.Name,
        RecipientPhone = s.Recipient.Phone,
        RecipientAddress = s.Recipient.Address,
        RecipientCity = s.Recipient.City,
        RecipientPostalCode = s.Recipient.PostalCode,
        RecipientCountry = s.Recipient.Country,
        SpecialInstructions = s.SpecialInstructions,
        DeclaredValue = s.DeclaredValue
    };

    public CreateShipmentRequest ToCreate() => new()
    {
        TrackingNumber = TrackingNumber?.Trim() ?? string.Empty,
        WeightKg = WeightKg ?? 0,
        RecipientName = RecipientName ?? string.Empty,
        RecipientPhone = RecipientPhone?.Trim() ?? string.Empty,
        RecipientAddress = RecipientAddress ?? string.Empty,
        RecipientCity = RecipientCity ?? string.Empty,
        RecipientPostalCode = Nullable(RecipientPostalCode),
        RecipientCountry = Nullable(RecipientCountry)?.ToUpperInvariant(),
        SpecialInstructions = Nullable(SpecialInstructions),
        DeclaredValue = DeclaredValue
    };

    public UpdateShipmentRequest ToUpdate() => new()
    {
        WeightKg = WeightKg,
        RecipientName = Nullable(RecipientName),
        RecipientPhone = Nullable(RecipientPhone),
        RecipientAddress = Nullable(RecipientAddress),
        RecipientCity = Nullable(RecipientCity),
        RecipientPostalCode = Nullable(RecipientPostalCode),
        RecipientCountry = Nullable(RecipientCountry)?.ToUpperInvariant(),
        SpecialInstructions = Nullable(SpecialInstructions),
        DeclaredValue = DeclaredValue
    };

    private static string? Nullable(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
