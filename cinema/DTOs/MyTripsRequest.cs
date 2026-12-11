namespace cinema.DTOs;

public record MyTripsRequest(
    int Limit = 20,
    string? Cursor = null);
