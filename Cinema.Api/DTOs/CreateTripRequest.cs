using Cinema.Api.Models;

namespace Cinema.Api.DTOs;

public record CreateTripRequest(
    Guid MovieId,
    string CinemaName,
    Format Format,
    DateTime? WatchedAt = null,
    decimal? PricePaid = null,
    string? Notes = null);
