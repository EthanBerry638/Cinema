using Cinema.Api.DTOs;
using Cinema.Api.Models;

namespace Cinema.Api.Tests;

public static class TestData
{
    public static User NewUser()
    {
        var id = Guid.NewGuid();
        return new User { Id = id, UserName = $"user-{id}", Email = $"user-email-{id}@test.com" };
    }

    public static Movie NewMovie(string title, string? posterPath = null) => new()
    {
        Id = Guid.NewGuid(),
        TmdbId = Random.Shared.Next(),
        Title = title,
        PosterPath = posterPath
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
}
