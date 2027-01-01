namespace ApexPost.Branch.Services.Sync;

public enum OutboxOperation
{
    CreateShipment,
    UpdateStatus,
    SaveIntake,
}

public enum OutboxState
{
    /// <summary>Waiting to be sent (or waiting for the next retry).</summary>
    Pending,

    /// <summary>The server refused it (for example 400). It is not sent again; the reason is kept.</summary>
    Failed,

    /// <summary>The server has a different version (409). The user chooses what happens next.</summary>
    Conflict,
}

/// <summary>One change made on the device that still has to reach the server.</summary>
public sealed class OutboxEntry
{
    /// <summary>A new GUID. It is also sent as the Idempotency-Key, so a repeat of this entry never writes twice.</summary>
    public string Id { get; set; } = Guid.NewGuid().ToString();

    public OutboxOperation Operation { get; set; }

    public string TrackingNumber { get; set; } = string.Empty;

    /// <summary>The JSON body of the request.</summary>
    public string PayloadJson { get; set; } = "{}";

    /// <summary>The shipment version the change was made against (sent as If-Match), or null when it was never read from the server.</summary>
    public string? BaseVersion { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }

    public int Attempts { get; set; }

    public string? LastError { get; set; }

    public DateTimeOffset? NextAttemptAtUtc { get; set; }

    public OutboxState State { get; set; } = OutboxState.Pending;

    /// <summary>For a conflict: the status and version the server has now.</summary>
    public string? ServerStatus { get; set; }

    public string? ServerVersion { get; set; }

    /// <summary>For a status change: the status the user chose on the device (shown next to the server's).</summary>
    public string? RequestedStatus { get; set; }

    public string Describe() => Operation switch
    {
        OutboxOperation.CreateShipment => $"New shipment {TrackingNumber}",
        OutboxOperation.UpdateStatus => $"{TrackingNumber}: status to {RequestedStatus}",
        OutboxOperation.SaveIntake => $"Intake of {TrackingNumber}",
        _ => TrackingNumber,
    };
}
