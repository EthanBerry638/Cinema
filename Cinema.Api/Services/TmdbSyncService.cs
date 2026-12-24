using System.Globalization;
using Cinema.Api.DTOs;
using Cinema.Api.Models;
using Cinema.Api.Repositories;
using Cinema.Api.Settings;
using Microsoft.Extensions.Options;

namespace Cinema.Api.Services;

public sealed class TmdbSyncService (
    ITmdbClient tmdbClient,
    IMovieRepository movieRepository,
    IOptions<TmdbSyncSettings> syncSettings,
    TimeProvider timeProvider,
    ILogger<TmdbSyncService> logger)
{
    private readonly ITmdbClient _tmdbClient = tmdbClient;
    private readonly IMovieRepository _movieRepository = movieRepository;
    private readonly IOptions<TmdbSyncSettings> _syncSettings = syncSettings;
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly ILogger _logger = logger;

    public async Task SyncNowPlaying(CancellationToken ct)
    {
        var tmdMovies = new List<TmdbMovieResponse>();
        var retryCount = 0;
        var isComplete = false;

        for (int i = 1; i <= _syncSettings.Value.MaxPages; i++)
        {
            TmdbResult<TmdbMovieListResponse> pagedResult;

            try
            {
                pagedResult = await _tmdbClient.GetNowPlaying(i, ct);

                if (pagedResult.Status is TmdbStatus.NotFound or TmdbStatus.Unauthorized)
                {
                    _logger.LogError("Encountered an error when contacting TMDB"); // Also could be a better message
                    if (i == 1) return;
                    break;
                }
            }
            catch (HttpRequestException)
            {
                _logger.LogError("Encountered an unexpected error when contacting TMDB"); // Probably could be better message
                if (i == 1) return;
                break;
            }

            if (pagedResult.IsSuccess)
            {
                retryCount = 0;
                tmdMovies.AddRange(pagedResult.Data.Results);
                if (i == _syncSettings.Value.MaxPages || i == pagedResult.Data.TotalPages) isComplete = true;
                if (i >= pagedResult.Data.TotalPages) break;

                if (i == _syncSettings.Value.MaxPages && pagedResult.Data.TotalPages > _syncSettings.Value.MaxPages)
                {
                    _logger.LogWarning(
                        "{DataTotalPages} pages were available. Only {I} pages were fetched",
                        pagedResult.Data.TotalPages,
                        i);
                }
                continue;
            }

            if (pagedResult.Status is TmdbStatus.RateLimited)
            {
                if (retryCount >= _syncSettings.Value.MaxRateLimitRetries)
                {
                    _logger.LogWarning(
                        "TMDB rate limit retries ({MaxRetries}) exhausted on page {Page}.",
                        _syncSettings.Value.MaxRateLimitRetries,
                        i);
                    break;
                }

                i--;
                retryCount++;

                if (pagedResult.RetryAfter is null)
                {
                    await Task.Delay(_syncSettings.Value.DefaultRetryAfter, _timeProvider, ct);
                }
                else
                {
                    var clampedRetryAfter = pagedResult.RetryAfter > _syncSettings.Value.MaxRetryAfter
                        ? _syncSettings.Value.MaxRetryAfter
                        : pagedResult.RetryAfter ?? _syncSettings.Value.DefaultRetryAfter;
                    await Task.Delay(clampedRetryAfter, _timeProvider, ct);
                }
            }
            else return;
        }

        if (tmdMovies.Count == 0) return;

        var movies = new List<Movie>();

        foreach (var tmdbMovie in tmdMovies)
        {
            if (string.IsNullOrWhiteSpace(tmdbMovie.Title))
            {
                _logger.LogWarning("Title is null or empty");
                continue;
            }

            var movie = new Movie
            {
                Id = Guid.NewGuid(),
                TmdbId = tmdbMovie.Id,
                Title = tmdbMovie.Title,
                Overview = string.IsNullOrWhiteSpace(tmdbMovie.Overview) ? null : tmdbMovie.Overview,
                PosterPath = string.IsNullOrWhiteSpace(tmdbMovie.PosterPath) ? null : tmdbMovie.PosterPath,
                ReleaseDateUk = DateOnly.TryParseExact(tmdbMovie.ReleaseDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ? parsed : null,
                CreatedAt = _timeProvider.GetUtcNow().UtcDateTime,
                TmdbVoteAverage = tmdbMovie.VoteAverage,
                TmdbVoteCount = tmdbMovie.VoteCount,
                IsNowPlayingUk = true
            };

            movies.Add(movie);
        }

        await _movieRepository.UpsertSummary(movies, ct);
        var uniqueIds = movies.Select(m => m.TmdbId).ToHashSet();
        if (isComplete) await _movieRepository.SyncNowPlaying(uniqueIds, ct);
    }
}
