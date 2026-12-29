using Cinema.Api.DTOs;
using Cinema.Api.Helpers;
using Cinema.Api.Repositories;
using Cinema.Api.Settings;
using Microsoft.Extensions.Options;

namespace Cinema.Api.Services;

public sealed class MovieService(IMovieRepository movieRepository, IOptions<TmdbSettings> tmdbSettings)
{
    private readonly IMovieRepository _movieRepository = movieRepository;
    private readonly string _posterBaseUrl = tmdbSettings.Value.PosterBaseUrl;

    public async Task<PagedResponse<MovieSummaryResponse>> GetMovies(
        int limit,
        string? cursor,
        string? search,
        CancellationToken ct)
    {
        CursorCodec.TryDecodeMovie(cursor, out var after);

        var normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();

        var movies = await _movieRepository.GetMovies(limit + 1, after, normalizedSearch, ct);

        var hasMore = movies.Count > limit;

        var items = movies
            .Take(limit)
            .Select(ToSummaryResponse)
            .ToList();

        if (!hasMore) return new PagedResponse<MovieSummaryResponse>(items, false, null);

        var last = movies[limit - 1];
        var nextCursor = CursorCodec.EncodeMovie(new MovieCursor(last.Title, last.ReleaseDateUk, last.Id));
        return new PagedResponse<MovieSummaryResponse>(items, true, nextCursor);
    }

    public async Task<MovieDetailsResponse?> GetMovie(Guid movieId, CancellationToken ct)
    {
        var movie = await _movieRepository.GetMovie(movieId, ct);

        return movie is not null ? ToDetailsResponse(movie) : null;
    }

    private MovieSummaryResponse ToSummaryResponse(MovieSummary movie) =>
        new(
            movie.Id,
            movie.Title,
            PosterUrlBuilder.Build(_posterBaseUrl, movie.PosterPath),
            movie.ReleaseDateUk,
            movie.TmdbVoteAverage,
            movie.TmdbVoteCount,
            movie.IsNowPlayingUk);

    private MovieDetailsResponse ToDetailsResponse(MovieDetails movie) =>
        new(
            movie.Id,
            movie.Title,
            movie.Overview,
            PosterUrlBuilder.Build(_posterBaseUrl, movie.PosterPath),
            movie.ReleaseDateUk,
            movie.RuntimeMinutes,
            movie.TmdbVoteAverage,
            movie.TmdbVoteCount,
            movie.IsNowPlayingUk);
}
