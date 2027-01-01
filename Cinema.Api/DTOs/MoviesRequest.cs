namespace Cinema.Api.DTOs;

public record MoviesRequest(
    int Limit = 20,
    string? Cursor = null,
    string? Search = null);
