namespace Cinema.Web.DTOs;

public record MovieSummaryResponse(
    Guid Id,
    string Title,
    string? PosterUrl,
    DateOnly? ReleaseDateUk,
    decimal? TmdbVoteAverage,
    int? TmdbVoteCount,
    bool IsNowPlayingUk);
