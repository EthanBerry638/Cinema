using Cinema.Web.Models;

namespace Cinema.Web.DTOs;

public record UpdateTripRequest(
    Guid MovieId,
    string CinemaName,
    Format Format,
    DateTime WatchedAt,
    decimal? PricePaid = null,
    string? Notes = null);
