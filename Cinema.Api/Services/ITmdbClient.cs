using Cinema.Api.DTOs;

namespace Cinema.Api.Services;

public interface ITmdbClient
{
    Task<TmdbResult<TmdbMovieListResponse>> GetNowPlaying(int page, CancellationToken ct);
    Task<TmdbResult<TmdbMovieListResponse>> GetUpcoming(int page, CancellationToken ct);
    Task<TmdbResult<TmdbMovieDetailsResponse>> GetMovieDetails(int tmdbId, CancellationToken ct);
}
