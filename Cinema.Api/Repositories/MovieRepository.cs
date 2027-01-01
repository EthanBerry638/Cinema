using Cinema.Api.Data;
using Cinema.Api.DTOs;
using Cinema.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Cinema.Api.Repositories;

public sealed class MovieRepository(CinemaDbContext db) : IMovieRepository
{
    private readonly CinemaDbContext _db = db;

    public async Task<int> UpsertSummary(IReadOnlyList<Movie> movies, CancellationToken ct)
    {
        if (movies.Count == 0) return 0;

        var uniqueMovies = new Dictionary<int, (Movie Movie, bool IsNowPlayingUk)>(movies.Count);

        foreach (var movie in movies)
        {
            if (uniqueMovies.TryGetValue(movie.TmdbId, out var existing))
                uniqueMovies[movie.TmdbId] = (movie, existing.IsNowPlayingUk || movie.IsNowPlayingUk);
            else
                uniqueMovies[movie.TmdbId] = (movie, movie.IsNowPlayingUk);
        }

        var ids = uniqueMovies.Values.Select(m => m.Movie.Id).ToArray();
        var tmdbIds = uniqueMovies.Values.Select(m => m.Movie.TmdbId).ToArray();
        var titles = uniqueMovies.Values.Select(m => m.Movie.Title).ToArray();
        var overviews = uniqueMovies.Values.Select(m => m.Movie.Overview).ToArray();
        var posterPaths = uniqueMovies.Values.Select(m => m.Movie.PosterPath).ToArray();
        var releaseDatesUk = uniqueMovies.Values.Select(m => m.Movie.ReleaseDateUk).ToArray();
        var tmdbVoteAverages = uniqueMovies.Values.Select(m => m.Movie.TmdbVoteAverage).ToArray();
        var tmdbVoteCounts = uniqueMovies.Values.Select(m => m.Movie.TmdbVoteCount).ToArray();
        var createdAts = uniqueMovies.Values.Select(m => m.Movie.CreatedAt).ToArray();
        var isNowPlayingUks = uniqueMovies.Values.Select(m => m.IsNowPlayingUk).ToArray();

        return await _db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "Movies" ("Id", "TmdbId", "Title", "Overview", "PosterPath", "ReleaseDateUk","TmdbVoteAverage",
                                  "TmdbVoteCount", "CreatedAt", "IsNowPlayingUk")
            SELECT *
            FROM UNNEST({ids}, {tmdbIds}, {titles}, {overviews}, {posterPaths}, {releaseDatesUk}, {tmdbVoteAverages},
                        {tmdbVoteCounts}, {createdAts}, {isNowPlayingUks})
            ON CONFLICT ("TmdbId") DO UPDATE
            SET
                "Title" = EXCLUDED."Title",
                "Overview" = EXCLUDED."Overview",
                "PosterPath" = EXCLUDED."PosterPath",
                "ReleaseDateUk" = CASE
                    WHEN "Movies"."LastSyncedAt" IS NULL THEN EXCLUDED."ReleaseDateUk"
                    ELSE "Movies"."ReleaseDateUk"
                END,
                "TmdbVoteAverage" = EXCLUDED."TmdbVoteAverage",
                "TmdbVoteCount" = EXCLUDED."TmdbVoteCount",
                "IsNowPlayingUk" = "Movies"."IsNowPlayingUk" OR EXCLUDED."IsNowPlayingUk"
            WHERE
                "Movies"."Title" IS DISTINCT FROM EXCLUDED."Title" OR
                "Movies"."Overview" IS DISTINCT FROM EXCLUDED."Overview" OR
                "Movies"."PosterPath" IS DISTINCT FROM EXCLUDED."PosterPath" OR
                ("Movies"."LastSyncedAt" IS NULL AND "Movies"."ReleaseDateUk" IS DISTINCT FROM EXCLUDED."ReleaseDateUk") OR
                "Movies"."TmdbVoteAverage" IS DISTINCT FROM EXCLUDED."TmdbVoteAverage" OR
                "Movies"."TmdbVoteCount" IS DISTINCT from EXCLUDED."TmdbVoteCount" OR
                (NOT "Movies"."IsNowPlayingUk" AND EXCLUDED."IsNowPlayingUk")
            """, ct);
    }

    public async Task<int> SyncNowPlaying(IReadOnlySet<int> tmdbIds, CancellationToken ct)
    {
        if (tmdbIds.Count == 0) return 0;

        var ids = tmdbIds.ToArray();

        return await _db.Movies
            .Where(m => m.IsNowPlayingUk != ids.Contains(m.TmdbId))
            .ExecuteUpdateAsync(s => s
                .SetProperty(m => m.IsNowPlayingUk, m => !m.IsNowPlayingUk), ct);
    }

    public async Task<List<MovieSummary>> GetMovies(int limit, MovieCursor? after, string? search, CancellationToken ct)
    {
        IQueryable<Movie> query = _db.Movies;

        if (search is not null)
        {
            var escaped = search
                .Replace(@"\", @"\\")
                .Replace("%", @"\%")
                .Replace("_", @"\_");

            var pattern = $"%{escaped}%";

            query = query.Where(m => EF.Functions.ILike(m.Title, pattern, @"\"));
        }

        if (after is not null)
        {
            query = query.Where(m => string.Compare(m.Title, after.Title) >= 0);

            if (after.ReleaseDateUk is not null)
            {
                query = query.Where(m =>
                    string.Compare(m.Title, after.Title) > 0 ||
                    (m.Title == after.Title && (
                        m.ReleaseDateUk < after.ReleaseDateUk ||
                        m.ReleaseDateUk == null ||
                        (m.ReleaseDateUk == after.ReleaseDateUk && m.Id.CompareTo(after.MovieId) < 0))));
            }
            else
            {
                query = query.Where(m =>
                    string.Compare(m.Title, after.Title) > 0 ||
                    m.Title == after.Title &&
                    m.ReleaseDateUk == null && m.Id.CompareTo(after.MovieId) < 0);
            }
        }

        return await query
            .OrderBy(m => m.Title)
            .ThenByDescending(m => m.ReleaseDateUk.HasValue)
            .ThenByDescending(m => m.ReleaseDateUk)
            .ThenByDescending(m => m.Id)
            .Take(limit)
            .Select(m => new MovieSummary(
                m.Id,
                m.Title,
                m.PosterPath,
                m.ReleaseDateUk,
                m.TmdbVoteAverage,
                m.TmdbVoteCount,
                m.IsNowPlayingUk))
            .ToListAsync(cancellationToken: ct);
    }

    public async Task<MovieDetails?> GetMovie(Guid movieId, CancellationToken ct)
    {
        return await _db.Movies
            .Where(m => m.Id == movieId)
            .Select(m => new MovieDetails(
                m.Id,
                m.Title,
                m.Overview,
                m.PosterPath,
                m.ReleaseDateUk,
                m.RuntimeMinutes,
                m.TmdbVoteAverage,
                m.TmdbVoteCount,
                m.IsNowPlayingUk))
            .FirstOrDefaultAsync(ct);
    }
}
