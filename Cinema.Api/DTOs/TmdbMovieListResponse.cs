namespace Cinema.Api.DTOs;

public record TmdbMovieListResponse(
    int Page,
    int TotalPages,
    IReadOnlyList<TmdbMovieResponse> Results);
