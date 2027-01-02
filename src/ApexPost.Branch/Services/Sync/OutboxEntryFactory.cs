using System.Text.Json;
using System.Text.Json.Serialization;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services.Sync;

/// <summary>Builds the outbox entry (and its JSON body) for each kind of change made on the device.</summary>
public static class OutboxEntryFactory
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static OutboxEntry ForIntake(IntakeRecord record, DateTimeOffset now) => new()
    {
        Operation = OutboxOperation.SaveIntake,
        TrackingNumber = record.TrackingNumber,
        CreatedAtUtc = now,
        PayloadJson = JsonSerializer.Serialize(
            new
            {
                trackingNumber = record.TrackingNumber,
                condition = record.Condition.ToString(),
                notes = string.IsNullOrWhiteSpace(record.Notes) ? null : record.Notes,
                latitude = record.Latitude,
                longitude = record.Longitude,
                accuracyMeters = record.AccuracyMeters,
                capturedAtUtc = record.ReceivedAtUtc,
            },
            Json),
    };

    public static OutboxEntry ForStatus(string trackingNumber, ShipmentStatus status, string? baseVersion, DateTimeOffset now) => new()
    {
        Operation = OutboxOperation.UpdateStatus,
        TrackingNumber = trackingNumber,
        BaseVersion = baseVersion,
        RequestedStatus = status.ToString(),
        CreatedAtUtc = now,
        PayloadJson = JsonSerializer.Serialize(new { status = status.ToString() }, Json),
    };

    public static OutboxEntry ForNewShipment(ShipmentDraft draft, DateTimeOffset now) => new()
    {
        Operation = OutboxOperation.CreateShipment,
        TrackingNumber = draft.TrackingNumber,
        CreatedAtUtc = now,
        PayloadJson = JsonSerializer.Serialize(
            new
            {
                trackingNumber = draft.TrackingNumber,
                weightKg = draft.WeightKg,
                recipientName = draft.RecipientName,
                recipientPhone = draft.RecipientPhone,
                recipientAddress = draft.RecipientAddress,
                recipientCity = draft.RecipientCity,
                recipientPostalCode = NullIfBlank(draft.RecipientPostalCode),
                recipientCountry = NullIfBlank(draft.RecipientCountry),
                specialInstructions = NullIfBlank(draft.SpecialInstructions),
                declaredValue = draft.DeclaredValue,
            },
            Json),
    };

    /// <summary>The shipment as the list shows it right after it was created on the device (status Created, not yet on the server).</summary>
    public static Shipment LocalShipment(ShipmentDraft draft, DateTimeOffset now) => new()
    {
        TrackingNumber = draft.TrackingNumber,
        Status = ShipmentStatus.Created,
        WeightKg = draft.WeightKg,
        RecipientName = draft.RecipientName,
        RecipientPhone = draft.RecipientPhone,
        RecipientAddress = draft.RecipientAddress,
        RecipientCity = draft.RecipientCity,
        RecipientPostalCode = NullIfBlank(draft.RecipientPostalCode),
        RecipientCountry = NullIfBlank(draft.RecipientCountry) ?? "US",
        SpecialInstructions = NullIfBlank(draft.SpecialInstructions),
        DeclaredValue = draft.DeclaredValue,
        CreatedAtUtc = now,
    };

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
