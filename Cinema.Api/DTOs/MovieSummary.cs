namespace Cinema.Api.DTOs;

public record MovieSummary(
    Guid Id,
    string Title,
    string? PosterPath,
    DateOnly? ReleaseDateUk,
    decimal? TmdbVoteAverage,
    int? TmdbVoteCount,
    bool IsNowPlayingUk);
