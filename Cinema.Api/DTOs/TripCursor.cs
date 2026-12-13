namespace Cinema.Api.DTOs;

public record TripCursor(
    DateTime WatchedAt,
    DateTime CreatedAt,
    Guid TripId);
