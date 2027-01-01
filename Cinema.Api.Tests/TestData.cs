using Cinema.Api.DTOs;
using Cinema.Api.Models;

namespace Cinema.Api.Tests;

public static class TestData
{
    private static int _nextTmdbId = 100_000;

    public static User NewUser()
    {
        var id = Guid.NewGuid();
        return new User { Id = id, UserName = $"user-{id}", Email = $"user-email-{id}@test.com" };
    }

    public static Movie NewMovie(
        string title,
        string? posterPath = null,
        Guid? id = null,
        int? tmdbId = null,
        string? overview = null,
        DateOnly? releaseDateUk = null,
        int? runtimeMinutes = null,
        decimal? tmdbVoteAverage = null,
        int? tmdbVoteCount = null,
        DateTime? createdAt = null,
        DateTime? lastSyncedAt = null,
        bool isNowPlayingUk = false) => new()
    {
        Id = id ?? Guid.NewGuid(),
        TmdbId = tmdbId ?? Interlocked.Increment(ref _nextTmdbId),
        Title = title,
        Overview = overview,
        PosterPath = posterPath,
        ReleaseDateUk = releaseDateUk,
        RuntimeMinutes = runtimeMinutes,
        TmdbVoteAverage = tmdbVoteAverage,
        TmdbVoteCount = tmdbVoteCount,
        CreatedAt = createdAt ?? DateTime.UtcNow,
        LastSyncedAt = lastSyncedAt,
        IsNowPlayingUk = isNowPlayingUk
    };

    public static Trip NewTrip(
        Guid userId,
        Guid movieId,
        DateTime watchedAt,
        Format format = Format.Standard,
        DateTime? createdAt = null,
        Guid? id = null,
        decimal? pricePaid = null,
        string? notes = null) => new()
    {
        Id = id ?? Guid.NewGuid(),
        UserId = userId,
        MovieId = movieId,
        CinemaName = $"Cinema {Guid.NewGuid():N}",
        Format = format,
        PricePaid = pricePaid,
        Notes = notes,
        WatchedAt = watchedAt,
        CreatedAt = createdAt ?? DateTime.UtcNow
    };

    public static TripSummary NewTripSummary(
        string title = "Test Movie",
        string? posterPath = "/poster.jpg",
        DateTime? watchedAt = null,
        string cinemaName = "Test Cinema",
        Format format = Format.Standard,
        decimal? pricePaid = null,
        string? notes = null,
        DateTime? createdAt = null,
        Guid? id = null,
        Guid? movieId = null) => new(
            id ?? Guid.NewGuid(),
            movieId ?? Guid.NewGuid(),
            title,
            posterPath,
            watchedAt ?? DateTime.UtcNow,
            cinemaName,
            format,
            pricePaid,
            notes,
            createdAt ?? DateTime.UtcNow);

    public static MovieSummary NewMovieSummary(
        string title = "Test Movie",
        string? posterPath = "/poster.jpg",
        DateOnly? releaseDateUk = null,
        decimal? tmdbVoteAverage = 7.5M,
        int? tmdbVoteCount = 100,
        bool isNowPlayingUk = false,
        Guid? id = null) => new(
            id ?? Guid.NewGuid(),
            title,
            posterPath,
            releaseDateUk,
            tmdbVoteAverage,
            tmdbVoteCount,
            isNowPlayingUk);

    public static MovieDetails NewMovieDetails(
        string title = "Test Movie",
        string? overview = "Test overview",
        string? posterPath = "/poster.jpg",
        DateOnly? releaseDateUk = null,
        int? runtimeMinutes = 120,
        decimal? tmdbVoteAverage = 7.5M,
        int? tmdbVoteCount = 100,
        bool isNowPlayingUk = false,
        Guid? id = null) => new(
            id ?? Guid.NewGuid(),
            title,
            overview,
            posterPath,
            releaseDateUk,
            runtimeMinutes,
            tmdbVoteAverage,
            tmdbVoteCount,
            isNowPlayingUk);

    public static CreateTripRequest NewCreateTripRequest(
        Guid? movieId = null,
        string cinemaName = "Odeon Leicester Square",
        Format format = Format.Standard,
        DateTime? watchedAt = null,
        decimal? pricePaid = null,
        string? notes = null) => new(
            movieId ?? Guid.NewGuid(),
            cinemaName,
            format,
            watchedAt,
            pricePaid,
            notes);

    public static UpdateTripRequest NewUpdateTripRequest(
        Guid? movieId = null,
        string cinemaName = "Odeon Leicester Square",
        Format format = Format.Standard,
        DateTime? watchedAt = null,
        decimal? pricePaid = null,
        string? notes = null) => new(
            movieId ?? Guid.NewGuid(),
            cinemaName,
            format,
            watchedAt ?? new DateTime(2026, 12, 12, 19, 30, 0, DateTimeKind.Utc),
            pricePaid,
            notes);

    public static TmdbMovieResponse NewTmdbMovieResponse(
        string title = "Test Movie",
        int? id = null,
        string? overview = "Test overview",
        string? posterPath = "/poster.jpg",
        string? releaseDate = "2026-12-01",
        decimal? voteAverage = 7.5M,
        int? voteCount = 100) => new(
            id ?? Interlocked.Increment(ref _nextTmdbId),
            title,
            overview,
            posterPath,
            releaseDate,
            voteAverage,
            voteCount);
}
