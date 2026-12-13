using Cinema.Web.Models;

namespace Cinema.Web.DTOs;

public record TripSummaryResponse(
    Guid Id,
    Guid MovieId,
    string Title,
    string? PosterUrl,
    DateTime WatchedAt,
    string CinemaName,
    Format Format,
    decimal? PricePaid,
    string? Notes);
