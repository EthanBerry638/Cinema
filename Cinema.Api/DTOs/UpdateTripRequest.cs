using Cinema.Api.Models;

namespace Cinema.Api.DTOs;

public record UpdateTripRequest(
    Guid MovieId,
    string CinemaName,
    Format Format,
    DateTime WatchedAt,
    decimal? PricePaid = null,
    string? Notes = null);
