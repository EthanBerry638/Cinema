using System.Globalization;
using Cinema.Api.DTOs;
using Cinema.Api.Models;
using Cinema.Api.Repositories;
using Cinema.Api.Settings;
using Microsoft.Extensions.Options;

namespace Cinema.Api.Services;

public sealed class TmdbSyncService(
    ITmdbClient tmdbClient,
    IMovieRepository movieRepository,
    IOptions<TmdbSyncSettings> syncSettings,
    TimeProvider timeProvider,
    ILogger<TmdbSyncService> logger)
{
    private readonly ITmdbClient _tmdbClient = tmdbClient;
    private readonly IMovieRepository _movieRepository = movieRepository;
    private readonly TmdbSyncSettings _syncSettings = syncSettings.Value;
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly ILogger<TmdbSyncService> _logger = logger;

    public async Task SyncNowPlaying(CancellationToken ct)
    {
        var tmdbMovies = new List<TmdbMovieResponse>();
        var retryCount = 0;
        var isComplete = false;

        for (var page = 1; page <= _syncSettings.MaxPages; page++)
        {
            TmdbResult<TmdbMovieListResponse> pagedResult;

            try
            {
                pagedResult = await _tmdbClient.GetNowPlaying(page, ct);

                if (pagedResult.Status is TmdbStatus.NotFound or TmdbStatus.Unauthorized)
                {
                    _logger.LogError(
                        "TMDB now-playing sync failed on page {Page} with status {Status}.",
                        page,
                        pagedResult.Status);
                    break;
                }
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError(
                    ex,
                    "Unexpected HTTP error fetching TMDB now-playing page {Page}.",
                    page);
                break;
            }

            if (pagedResult.IsSuccess)
            {
                retryCount = 0;
                tmdbMovies.AddRange(pagedResult.Data.Results);
                if (page == _syncSettings.MaxPages || page >= pagedResult.Data.TotalPages) isComplete = true;
                if (page >= pagedResult.Data.TotalPages) break;

                if (page == _syncSettings.MaxPages && pagedResult.Data.TotalPages > _syncSettings.MaxPages)
                {
                    _logger.LogWarning(
                        "TMDB now-playing returned {TotalPages} pages; capped at {MaxPages}.",
                        pagedResult.Data.TotalPages,
                        page);
                }
                continue;
            }

            if (retryCount >= _syncSettings.MaxRateLimitRetries)
            {
                _logger.LogWarning(
                    "TMDB rate limit retries ({MaxRetries}) exhausted on page {Page}.",
                    _syncSettings.MaxRateLimitRetries,
                    page);
                break;
            }

            page--;
            retryCount++;

            if (pagedResult.RetryAfter is null)
            {
                await Task.Delay(_syncSettings.DefaultRetryAfter, _timeProvider, ct);
            }
            else
            {
                var clampedRetryAfter = pagedResult.RetryAfter > _syncSettings.MaxRetryAfter
                    ? _syncSettings.MaxRetryAfter
                    : pagedResult.RetryAfter ?? _syncSettings.DefaultRetryAfter;
                await Task.Delay(clampedRetryAfter, _timeProvider, ct);
            }
        }

        var movies = new List<Movie>();

        foreach (var tmdbMovie in tmdbMovies)
        {
            if (string.IsNullOrWhiteSpace(tmdbMovie.Title))
            {
                _logger.LogWarning(
                    "Skipping TMDB movie {TmdbId} with blank title.",
                    tmdbMovie.Id);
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

        if (movies.Count == 0) return;

        var upserted = await _movieRepository.UpsertSummary(movies, ct);
        var synced = isComplete
            ? await _movieRepository.SyncNowPlaying(movies.Select(m => m.TmdbId).ToHashSet(), ct)
            : 0;

        _logger.LogInformation(
            "TMDB now-playing sync finished (Complete: {IsComplete}): fetched {Fetched}, upserted {Upserted}, flags updated {Synced}.",
            isComplete,
            movies.Count,
            upserted,
            synced);
    }
}
