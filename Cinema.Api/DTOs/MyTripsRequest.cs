namespace Cinema.Api.DTOs;

public record MyTripsRequest(
    int Limit = 20,
    string? Cursor = null);
