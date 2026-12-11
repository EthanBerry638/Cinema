using Cinema.Models;

namespace Cinema.DTOs;

public record TripSummary(
    Guid Id,
    Guid MovieId,
    string Title,
    string? PosterPath,
    DateTime WatchedAt,
    string CinemaName,
    Format Format,
    decimal? PricePaid,
    string? Notes,
    DateTime CreatedAt);
