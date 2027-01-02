namespace ApexPost.Branch.Services.Sync;

/// <summary>The HTTP request an outbox entry turns into. Built from the entry alone, so it can be tested without a network.</summary>
public sealed record OutboxRequest(HttpMethod Method, string Path, string Body, string IdempotencyKey, string? IfMatch);

public static class OutboxRequestBuilder
{
    public static OutboxRequest Build(OutboxEntry entry) => entry.Operation switch
    {
        OutboxOperation.CreateShipment => new(HttpMethod.Post, "/api/v2/shipments", entry.PayloadJson, entry.Id, null),
        OutboxOperation.UpdateStatus => new(HttpMethod.Patch, $"/api/v2/shipments/{Uri.EscapeDataString(entry.TrackingNumber)}/status", entry.PayloadJson, entry.Id, entry.BaseVersion),
        OutboxOperation.SaveIntake => new(HttpMethod.Post, "/api/intakes", entry.PayloadJson, entry.Id, null),
        _ => throw new ArgumentOutOfRangeException(nameof(entry), entry.Operation, "Unknown outbox operation"),
    };
}
