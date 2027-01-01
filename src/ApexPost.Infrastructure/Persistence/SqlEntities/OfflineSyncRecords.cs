namespace ApexPost.Infrastructure.Persistence.SqlEntities;

/// <summary>A counter intake (a parcel received at the counter) sent by the Branch app. The photo stays on the device.</summary>
public sealed class IntakeRecord
{
    public Guid Id { get; set; }
    public string TrackingNumber { get; set; } = string.Empty;
    public string Condition { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public double? AccuracyMeters { get; set; }
    public DateTimeOffset CapturedAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }

    /// <summary>Value of the Idempotency-Key header of the request that created this row.</summary>
    public string IdempotencyKey { get; set; } = string.Empty;

    /// <summary>Value of the X-Device-Id header (the id the app keeps in secure storage).</summary>
    public string? DeviceId { get; set; }

    /// <summary>The signed-in staff member (JWT subject).</summary>
    public string StaffId { get; set; } = string.Empty;
}

/// <summary>A processed Idempotency-Key with the first response, so a repeat gets the same answer without a second write.</summary>
public sealed class IdempotencyKeyRecord
{
    public string Key { get; set; } = string.Empty;

    /// <summary>The caller (JWT subject). The same key from another caller is a different entry.</summary>
    public string Subject { get; set; } = string.Empty;
    public string Method { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public int StatusCode { get; set; }
    public string? ContentType { get; set; }
    public string? ResponseBody { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
