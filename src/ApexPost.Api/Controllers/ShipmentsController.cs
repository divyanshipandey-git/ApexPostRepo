using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ApexPost.Api.DTOs;
using ApexPost.Api.DTOs.v2;
using ApexPost.Api.Routing;
using ApexPost.Api.Services;

namespace ApexPost.Api.Controllers;

/// <summary>
/// Manages tracked shipments. Version 1 is deprecated; version 2 returns a nested recipient and the latest scan.
/// </summary>
/// <remarks>
/// The actions only translate HTTP to a service call. Validation is done by the framework
/// ([ApiController] + DataAnnotations on the DTOs) and business rules, not-found and conflict handling are done
/// by <see cref="IShipmentApiService"/>, which throws exceptions that the global exception handler turns into
/// problem details.
/// </remarks>
[ApiController]
[ApiVersion("1.0", Deprecated = true)]
[ApiVersion("2.0")]
[Route("api/v{version:apiVersion}/shipments")]
[Tags("Shipments")]
[Authorize]
[EnableRateLimiting("ApiPolicy")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
public sealed class ShipmentsController : ControllerBase
{
    private const string TrackingNumberRoute = "{trackingNumber:" + TrackingNumberRouteConstraint.Name + "}";

    private readonly IShipmentApiService _shipments;

    public ShipmentsController(IShipmentApiService shipments)
    {
        _shipments = shipments ?? throw new ArgumentNullException(nameof(shipments));
    }

    // ------------------------------------------------------------------ list

    /// <summary>Get a paged list of shipments (v1).</summary>
    /// <param name="filter">Paging and filter parameters. Default page size is 20, maximum 50.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    [HttpGet(Name = nameof(GetShipmentsV1))]
    [EndpointSummary("List shipments (v1)")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType<PagedResponse<ShipmentSummary>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResponse<ShipmentSummary>>> GetShipmentsV1(
        [FromQuery] ShipmentFilter filter, CancellationToken cancellationToken)
        => await _shipments.GetShipmentsAsync(filter, cancellationToken);

    /// <summary>Get a paged list of shipments with nested recipient and latest scan (v2). For non-admin callers the recipient phone is masked; open one shipment to read it in full.</summary>
    /// <param name="filter">Paging and filter parameters. Default page size is 20, maximum 50.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    [HttpGet(Name = nameof(GetShipmentsV2))]
    [EndpointSummary("List shipments (v2)")]
    [MapToApiVersion("2.0")]
    [ProducesResponseType<V2PagedResponse<V2ShipmentSummary>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<V2PagedResponse<V2ShipmentSummary>>> GetShipmentsV2(
        [FromQuery] ShipmentFilter filter, CancellationToken cancellationToken)
        => await _shipments.GetShipmentsV2Async(filter, cancellationToken, maskRecipientPhone: !User.IsInRole("Admin"));

    // ------------------------------------------------------------------- get

    /// <summary>Get one shipment by tracking number, including all scans (v1).</summary>
    /// <param name="trackingNumber">Tracking number in format APX-NNNNNNNN.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    [HttpGet(TrackingNumberRoute, Name = nameof(GetShipmentV1))]
    [EndpointSummary("Get a shipment (v1)")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType<ShipmentDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ShipmentDetail>> GetShipmentV1(string trackingNumber, CancellationToken cancellationToken)
    {
        var detail = await _shipments.GetShipmentAsync(trackingNumber, cancellationToken, ScanVisibility.RestrictTo(User));
        await AddEtagAsync(trackingNumber, cancellationToken);
        return detail;
    }

    /// <summary>Get one shipment with nested recipient and latest scan (v2).</summary>
    /// <param name="trackingNumber">Tracking number in format APX-NNNNNNNN.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    [HttpGet(TrackingNumberRoute, Name = nameof(GetShipmentV2))]
    [EndpointSummary("Get a shipment (v2)")]
    [MapToApiVersion("2.0")]
    [ProducesResponseType<V2ShipmentDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<V2ShipmentDetail>> GetShipmentV2(string trackingNumber, CancellationToken cancellationToken)
    {
        var detail = await _shipments.GetShipmentV2Async(trackingNumber, cancellationToken, ScanVisibility.RestrictTo(User));
        await AddEtagAsync(trackingNumber, cancellationToken);
        return detail;
    }

    /// <summary>The ETag is the row version of the shipment. A client sends it back as If-Match when it changes the status.</summary>
    private async Task AddEtagAsync(string trackingNumber, CancellationToken cancellationToken)
        => Response.Headers.ETag = "\"" + await _shipments.GetVersionAsync(trackingNumber, cancellationToken) + "\"";

    // ---------------------------------------------------------------- create

    /// <summary>Create a shipment (v1). Requires the Admin role.</summary>
    /// <param name="request">The shipment to create. The tracking number must be unique and match APX-NNNNNNNN.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    [HttpPost(Name = nameof(CreateShipmentV1))]
    [Authorize(Policy = "AdminOnly")]
    [EndpointSummary("Create a shipment (v1)")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType<ShipmentDetail>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ShipmentDetail>> CreateShipmentV1(
        [FromBody] CreateShipmentRequest request, CancellationToken cancellationToken)
    {
        var created = await _shipments.CreateShipmentAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetShipmentV1), new { version = "1", trackingNumber = created.TrackingNumber }, created);
    }

    /// <summary>Create a shipment (v2). Requires the Admin role.</summary>
    /// <param name="request">The shipment to create. The tracking number must be unique and match APX-NNNNNNNN.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    [HttpPost(Name = nameof(CreateShipmentV2))]
    [Authorize(Policy = "AdminOnly")]
    [EndpointSummary("Create a shipment (v2)")]
    [MapToApiVersion("2.0")]
    [ProducesResponseType<V2ShipmentDetail>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<V2ShipmentDetail>> CreateShipmentV2(
        [FromBody] CreateShipmentRequest request, CancellationToken cancellationToken)
    {
        var created = await _shipments.CreateShipmentV2Async(request, cancellationToken);
        return CreatedAtAction(nameof(GetShipmentV2), new { version = "2", trackingNumber = created.TrackingNumber }, created);
    }

    // ---------------------------------------------------------------- update

    /// <summary>Update the editable details of a shipment (v1). Only allowed while the status is Created. Requires the Admin role.</summary>
    /// <param name="trackingNumber">Tracking number in format APX-NNNNNNNN.</param>
    /// <param name="request">The fields to change.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    [HttpPut(TrackingNumberRoute, Name = nameof(UpdateShipmentV1))]
    [Authorize(Policy = "AdminOnly")]
    [EndpointSummary("Replace shipment details (v1)")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType<ShipmentDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ShipmentDetail>> UpdateShipmentV1(
        string trackingNumber, [FromBody] UpdateShipmentRequest request, CancellationToken cancellationToken)
        => await _shipments.UpdateShipmentAsync(trackingNumber, request, cancellationToken);

    /// <summary>Update the editable details of a shipment (v2). Only allowed while the status is Created. Requires the Admin role.</summary>
    /// <param name="trackingNumber">Tracking number in format APX-NNNNNNNN.</param>
    /// <param name="request">The fields to change.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    [HttpPut(TrackingNumberRoute, Name = nameof(UpdateShipmentV2))]
    [Authorize(Policy = "AdminOnly")]
    [EndpointSummary("Replace shipment details (v2)")]
    [MapToApiVersion("2.0")]
    [ProducesResponseType<V2ShipmentDetail>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<V2ShipmentDetail>> UpdateShipmentV2(
        string trackingNumber, [FromBody] UpdateShipmentRequest request, CancellationToken cancellationToken)
        => await _shipments.UpdateShipmentV2Async(trackingNumber, request, cancellationToken);

    // ---------------------------------------------------------------- status

    /// <summary>
    /// Change the status of a shipment (v1 and v2). Allowed transitions:
    /// Created → PickedUp → InTransit → OutForDelivery → Delivered, and Failed from any non-final state.
    /// Requires the Courier role.
    /// </summary>
    /// <param name="trackingNumber">Tracking number in format APX-NNNNNNNN.</param>
    /// <param name="request">The new status. Delivered needs a reason and a recipient signature.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    [HttpPatch(TrackingNumberRoute + "/status", Name = nameof(UpdateShipmentStatus))]
    [EndpointSummary("Change shipment status")]
    [Authorize(Policy = "CourierOnly")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateShipmentStatus(
        string trackingNumber, [FromBody] UpdateStatusRequest request, CancellationToken cancellationToken)
    {
        // Optional If-Match header: the ETag the client got from GET. A different version answers 409 with the current one.
        var ifMatch = Request.Headers.IfMatch.ToString().Trim().Trim('"');
        await _shipments.UpdateShipmentStatusAsync(trackingNumber, request, cancellationToken, ifMatch);

        // The new version, so a client that works offline can send its next change against it without reading the shipment again.
        await AddEtagAsync(trackingNumber, cancellationToken);
        return NoContent();
    }

    // ---------------------------------------------------------------- delete

    /// <summary>Delete a shipment (v1 and v2). Only allowed while the status is Created. Requires the Admin role.</summary>
    /// <param name="trackingNumber">Tracking number in format APX-NNNNNNNN.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    [HttpDelete(TrackingNumberRoute, Name = nameof(DeleteShipment))]
    [EndpointSummary("Delete a shipment")]
    [Authorize(Policy = "AdminOnly")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteShipment(string trackingNumber, CancellationToken cancellationToken)
    {
        await _shipments.DeleteShipmentAsync(trackingNumber, cancellationToken);
        return NoContent();
    }
}
