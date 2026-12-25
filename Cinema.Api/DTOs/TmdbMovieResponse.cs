namespace Cinema.Api.DTOs;

public record TmdbMovieResponse(
    int Id,
    string Title,
    string? Overview,
    string? PosterPath,
    string? ReleaseDate,
    decimal? VoteAverage,
    int? VoteCount);
