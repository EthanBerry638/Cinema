using Cinema.Api.DTOs;

namespace Cinema.Api.Services;

public interface ITmdbClient
{
    Task<TmdbMovieListResponse> GetNowPlaying(int page, CancellationToken ct);
    Task<TmdbMovieListResponse> GetUpcoming(int page, CancellationToken ct);
    Task<TmdbMovieDetailsResponse?> GetMovieDetails(int tmdbId, CancellationToken ct);
}
