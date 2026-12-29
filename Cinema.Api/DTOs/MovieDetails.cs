namespace Cinema.Api.DTOs;

public record MovieDetails(
    Guid Id,
    string Title,
    string? Overview,
    string? PosterPath,
    DateOnly? ReleaseDateUk,
    int? RuntimeMinutes,
    decimal? TmdbVoteAverage,
    int? TmdbVoteCount,
    bool IsNowPlayingUk);
