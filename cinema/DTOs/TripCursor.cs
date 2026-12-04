namespace cinema.DTOs;

public record TripCursor(
    DateTime WatchedAt,
    DateTime CreatedAt,
    Guid TripId);