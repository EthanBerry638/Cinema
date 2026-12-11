using System.Security.Claims;
using Cinema.DTOs;
using Cinema.Services;
using Cinema.Settings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Cinema.Controllers;

[ApiController]
[Route("api/trips")]
[Authorize]
public sealed class TripController(TripService tripService) : ControllerBase
{
    private readonly TripService _tripService = tripService;

    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [EnableRateLimiting(TripRateLimitSettings.PolicyName)]
    [HttpGet("/api/me/trips")]
    public async Task<ActionResult<PagedResponse<TripSummaryResponse>>> MyTrips(
        [FromQuery] MyTripsRequest request,
        CancellationToken ct = default)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return Challenge();

        var trips = await _tripService.MyTrips(userId, request.Limit, request.Cursor, ct);

        return Ok(trips);
    }

    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [EnableRateLimiting(TripRateLimitSettings.PolicyName)]
    [HttpDelete("{tripId}")]
    public async Task<ActionResult<bool>> DeleteTrip(Guid tripId, CancellationToken ct = default)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return Challenge();

        return await _tripService.DeleteTrip(userId, tripId, ct) ? NoContent() : NotFound();
    }
}
