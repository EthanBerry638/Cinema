namespace Cinema.Api.DTOs;

public record TmdbMovieDetailsResponse(
    int Id,
    string Title,
    string? Overview,
    string? PosterPath,
    string? ReleaseDate,
    decimal? VoteAverage,
    int? VoteCount,
    int? Runtime,
    TmdbReleaseDatesResponse? ReleaseDates);
