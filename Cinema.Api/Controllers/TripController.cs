using System.Security.Claims;
using Cinema.Api.DTOs;
using Cinema.Api.Services;
using Cinema.Api.Settings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Cinema.Api.Controllers;

[ApiController]
[Route("api/trips")]
[Authorize]
[EnableRateLimiting(TripRateLimitSettings.PolicyName)]
public sealed class TripController(TripService tripService) : ControllerBase
{
    private readonly TripService _tripService = tripService;

    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [HttpGet("/api/me/trips")]
    public async Task<ActionResult<PagedResponse<TripSummaryResponse>>> MyTrips(
        [FromQuery] MyTripsRequest request,
        CancellationToken ct = default)
    {
        if (!TryGetUserId(out var userId))
            return Challenge();

        var trips = await _tripService.MyTrips(userId, request.Limit, request.Cursor, ct);

        return Ok(trips);
    }

    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [HttpGet("{tripId}")]
    public async Task<ActionResult<TripSummaryResponse>> GetTrip(Guid tripId, CancellationToken ct = default)
    {
        if (!TryGetUserId(out var userId))
            return Challenge();

        var trip = await _tripService.GetTrip(userId: userId, tripId: tripId, ct);

        return trip is not null ? Ok(trip) : NotFound();
    }

    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [HttpPut("{tripId}")]
    public async Task<ActionResult<TripSummaryResponse>> UpdateTrip(
        Guid tripId,
        UpdateTripRequest request,
        CancellationToken ct = default)
    {
        if (!TryGetUserId(out var userId))
            return Challenge();

        var updated = await _tripService.UpdateTrip(userId: userId, tripId: tripId, request, ct);

        return updated is not null ? Ok(updated) : NotFound();
    }

    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [HttpPost]
    public async Task<ActionResult<TripSummaryResponse>> CreateTrip(
        CreateTripRequest request,
        CancellationToken ct = default)
    {
        if (!TryGetUserId(out var userId))
            return Challenge();

        var created = await _tripService.CreateTrip(userId, request, ct);

        return created is not null
            ? CreatedAtAction(nameof(GetTrip), new { tripId = created.Id }, created)
            : NotFound();
    }

    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [HttpDelete("{tripId}")]
    public async Task<ActionResult> DeleteTrip(Guid tripId, CancellationToken ct = default)
    {
        if (!TryGetUserId(out var userId))
            return Challenge();

        return await _tripService.DeleteTrip(userId: userId, tripId: tripId, ct) ? NoContent() : NotFound();
    }

    private bool TryGetUserId(out Guid userId) =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
}
