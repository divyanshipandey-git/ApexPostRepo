using System.ComponentModel.DataAnnotations;

namespace ApexPost.Api.DTOs;

/// <summary>A parcel received at the branch counter. The photo stays on the device and is not part of the request.</summary>
public sealed class CreateIntakeRequest
{
    /// <summary>Tracking number in format APX-NNNNNNNN.</summary>
    [Required, RegularExpression(@"^APX-\d{8}$")]
    public string TrackingNumber { get; set; } = string.Empty;

    /// <summary>Good, Damaged, Opened or Wet.</summary>
    [Required, RegularExpression("^(Good|Damaged|Opened|Wet)$")]
    public string Condition { get; set; } = string.Empty;

    /// <summary>Free text note, at most 500 characters.</summary>
    [StringLength(500)]
    public string? Notes { get; set; }

    /// <summary>Latitude of the counter reading, if the user allowed location.</summary>
    [Range(-90, 90)]
    public double? Latitude { get; set; }

    /// <summary>Longitude of the counter reading, if the user allowed location.</summary>
    [Range(-180, 180)]
    public double? Longitude { get; set; }

    /// <summary>Reported accuracy of the reading in metres.</summary>
    [Range(0, 100000)]
    public double? AccuracyMeters { get; set; }

    /// <summary>When the intake was captured on the device (UTC).</summary>
    [Required]
    public DateTimeOffset? CapturedAtUtc { get; set; }
}

/// <summary>The stored intake.</summary>
public sealed record IntakeResponse(Guid Id, string TrackingNumber, DateTimeOffset CreatedAtUtc);
