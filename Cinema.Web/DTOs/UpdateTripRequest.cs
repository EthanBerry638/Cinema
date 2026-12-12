namespace Cinema.Web.Models;

public record UpdateTripRequest(
    Guid MovieId,
    string CinemaName,
    Format Format,
    DateTime WatchedAt,
    decimal? PricePaid = null,
    string? Notes = null);
