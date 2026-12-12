namespace Cinema.Web.Models;

public record CreateTripRequest(
    Guid MovieId,
    string CinemaName,
    Format Format,
    DateTime? WatchedAt = null,
    decimal? PricePaid = null,
    string? Notes = null);
