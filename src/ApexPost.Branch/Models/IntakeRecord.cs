namespace ApexPost.Branch.Models;

public enum ParcelCondition
{
    Good,
    Damaged,
    Wet,
    Opened,
}

/// <summary>
/// What the counter staff recorded when a parcel was received: condition, notes, a photo and where it happened.
/// The API has no endpoint for this, so the record and the photo stay on the device (see MAUI-DESIGN.md and WEEK9-DESIGN.md).
/// </summary>
public sealed class IntakeRecord
{
    public string TrackingNumber { get; set; } = string.Empty;

    public DateTimeOffset ReceivedAtUtc { get; set; }

    public ParcelCondition Condition { get; set; } = ParcelCondition.Good;

    public string Notes { get; set; } = string.Empty;

    /// <summary>File name inside the intake photo folder (not a full path, so it survives an app update).</summary>
    public string? PhotoFile { get; set; }

    public long PhotoBytes { get; set; }

    public double? Latitude { get; set; }

    public double? Longitude { get; set; }

    public double? AccuracyMeters { get; set; }

    public DateTimeOffset? LocationAtUtc { get; set; }

    public double? FixSeconds { get; set; }

    public bool HasLocation => Latitude.HasValue && Longitude.HasValue;

    public bool HasPhoto => !string.IsNullOrEmpty(PhotoFile);
}
