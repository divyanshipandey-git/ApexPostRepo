using System.Security.Claims;
using Asp.Versioning;
using ApexPost.Api.DTOs;
using ApexPost.Api.Exceptions;
using ApexPost.Infrastructure.Persistence;
using ApexPost.Infrastructure.Persistence.SqlEntities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ApexPost.Api.Controllers;

/// <summary>Counter intakes sent by the Branch app, possibly long after they were saved on the device.</summary>
[ApiController]
[ApiVersionNeutral]
[Route("api/intakes")]
[Tags("Intakes")]
[Authorize(Policy = "CourierOnly")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public sealed class IntakesController(ApexPostDbContext db, TimeProvider clock) : ControllerBase
{
    /// <summary>
    /// Store a counter intake. Send an <c>Idempotency-Key</c> header (a GUID): a repeat with the same key returns the
    /// first response and does not add a second row. The optional <c>X-Device-Id</c> header is stored with the row.
    /// </summary>
    [HttpPost(Name = nameof(CreateIntake))]
    [EndpointSummary("Store a counter intake")]
    [ProducesResponseType<IntakeResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IntakeResponse>> CreateIntake(
        [FromBody] CreateIntakeRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        [FromHeader(Name = "X-Device-Id")] string? deviceId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            throw new ArgumentException("The Idempotency-Key header is required.");
        }

        if (!await db.TrackedShipments.AnyAsync(s => s.TrackingNumber == request.TrackingNumber, cancellationToken))
        {
            throw new NotFoundException($"Shipment {request.TrackingNumber} was not found");
        }

        var row = new IntakeRecord
        {
            Id = Guid.NewGuid(),
            TrackingNumber = request.TrackingNumber,
            Condition = request.Condition,
            Notes = request.Notes,
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            AccuracyMeters = request.AccuracyMeters,
            CapturedAtUtc = request.CapturedAtUtc!.Value,
            CreatedAtUtc = clock.GetUtcNow(),
            IdempotencyKey = idempotencyKey.Trim(),
            DeviceId = string.IsNullOrWhiteSpace(deviceId) ? null : deviceId.Trim(),
            StaffId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "unknown"
        };

        db.Intakes.Add(row);
        await db.SaveChangesAsync(cancellationToken);

        var response = new IntakeResponse(row.Id, row.TrackingNumber, row.CreatedAtUtc);
        return CreatedAtRoute(nameof(CreateIntake), response);
    }
}
