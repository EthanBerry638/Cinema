namespace Cinema.Api.DTOs;

public record MovieDetailsResponse(
    Guid Id,
    string Title,
    string? Overview,
    string? PosterUrl,
    DateOnly? ReleaseDateUk,
    int? RuntimeMinutes,
    decimal? TmdbVoteAverage,
    int? TmdbVoteCount,
    bool IsNowPlayingUk);
