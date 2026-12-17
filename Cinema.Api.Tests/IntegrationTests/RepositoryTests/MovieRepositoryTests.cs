using Cinema.Api.Models;
using Cinema.Api.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Cinema.Api.Tests.IntegrationTests.RepositoryTests;

public sealed class MovieRepositoryTests(PostgresFixture fixture)
{
    [Fact]
    public async Task UpsertSummary_ShouldUpdateMovies_WhenPassedMoviesThatAlreadyExist()
    {
        var ct = TestContext.Current.CancellationToken;
        var createdAt1 = new DateTime(2026, 12, 10, 18, 0, 0, DateTimeKind.Utc);
        var createdAt2 = new DateTime(2026, 12, 10, 19, 0, 0, DateTimeKind.Utc);
        var untouchedCreatedAt = new DateTime(2026, 12, 10, 20, 0, 0, DateTimeKind.Utc);
        var existing1 = TestData.NewMovie(
            title: "Original One",
            posterPath: "/orig1.jpg",
            overview: "Original overview 1",
            releaseDateUk: new DateOnly(2026, 11, 1),
            tmdbVoteAverage: 6.5M,
            tmdbVoteCount: 100,
            createdAt: createdAt1,
            isNowPlayingUk: false);
        var existing2 = TestData.NewMovie(
            title: "Original Two",
            posterPath: null,
            overview: null,
            releaseDateUk: null,
            tmdbVoteAverage: null,
            tmdbVoteCount: null,
            createdAt: createdAt2,
            isNowPlayingUk: false);
        var untouched = TestData.NewMovie(
            title: "Untouched Movie",
            posterPath: "/untouched.jpg",
            overview: "Should not change",
            releaseDateUk: new DateOnly(2026, 10, 15),
            tmdbVoteAverage: 7.2M,
            tmdbVoteCount: 250,
            createdAt: untouchedCreatedAt,
            isNowPlayingUk: false);
        await fixture.Seed(movies: [existing1, existing2, untouched]);
        var update1 = TestData.NewMovie(
            title: "Updated One",
            posterPath: "/updated1.jpg",
            id: Guid.Empty,
            tmdbId: existing1.TmdbId,
            overview: "Updated overview 1",
            releaseDateUk: new DateOnly(2026, 11, 15),
            tmdbVoteAverage: 8.1M,
            tmdbVoteCount: 540,
            createdAt: createdAt1.AddDays(5),
            isNowPlayingUk: true);
        var update2 = TestData.NewMovie(
            title: "Updated Two",
            posterPath: "/updated2.jpg",
            id: Guid.Empty,
            tmdbId: existing2.TmdbId,
            overview: "Updated overview 2",
            releaseDateUk: new DateOnly(2026, 12, 1),
            tmdbVoteAverage: 7.4M,
            tmdbVoteCount: 310,
            createdAt: createdAt2.AddDays(5),
            isNowPlayingUk: false);

        await using var db = fixture.CreateDbContext();
        var repository = new MovieRepository(db);

        var affected = await repository.UpsertSummary([update1, update2], ct);

        Assert.Equal(2, affected);
        await using var verifyDb = fixture.CreateDbContext();
        var saved1 = await verifyDb.Movies.SingleAsync(m => m.TmdbId == existing1.TmdbId, ct);
        var saved2 = await verifyDb.Movies.SingleAsync(m => m.TmdbId == existing2.TmdbId, ct);
        var savedUntouched = await verifyDb.Movies.SingleAsync(m => m.TmdbId == untouched.TmdbId, ct);
        AssertSummaryFieldsEqual(update1, saved1);
        Assert.Equal(existing1.Id, saved1.Id);
        Assert.Equal(createdAt1, saved1.CreatedAt);
        Assert.Null(saved1.RuntimeMinutes);
        Assert.Null(saved1.LastSyncedAt);
        AssertSummaryFieldsEqual(update2, saved2);
        Assert.Equal(existing2.Id, saved2.Id);
        Assert.Equal(createdAt2, saved2.CreatedAt);
        Assert.Null(saved2.RuntimeMinutes);
        Assert.Null(saved2.LastSyncedAt);
        AssertSummaryFieldsEqual(untouched, savedUntouched);
        Assert.Equal(untouched.Id, savedUntouched.Id);
        Assert.Equal(untouchedCreatedAt, savedUntouched.CreatedAt);
    }

    [Fact]
    public async Task UpsertSummary_ShouldWriteMovies_WhenPassedMoviesThatDoNotYetExist()
    {
        var ct = TestContext.Current.CancellationToken;
        var newNowPlaying = TestData.NewMovie(
            title: "Fight Club",
            posterPath: "/fightclub.jpg",
            id: Guid.Empty,
            overview: "An insomniac office worker.",
            releaseDateUk: new DateOnly(1999, 11, 12),
            tmdbVoteAverage: 8.4M,
            tmdbVoteCount: 29000,
            isNowPlayingUk: true);
        var newUpcomingWithNulls = TestData.NewMovie(
            title: "Untitled Sci-Fi",
            posterPath: null,
            id: Guid.Empty,
            overview: null,
            releaseDateUk: null,
            tmdbVoteAverage: null,
            tmdbVoteCount: null,
            isNowPlayingUk: false);

        await using var db = fixture.CreateDbContext();
        var repository = new MovieRepository(db);

        var affected = await repository.UpsertSummary([newNowPlaying, newUpcomingWithNulls], ct);

        Assert.Equal(2, affected);
        await using var verifyDb = fixture.CreateDbContext();
        var saved1 = await verifyDb.Movies.SingleAsync(m => m.TmdbId == newNowPlaying.TmdbId, ct);
        var saved2 = await verifyDb.Movies.SingleAsync(m => m.TmdbId == newUpcomingWithNulls.TmdbId, ct);
        Assert.NotEqual(Guid.Empty, saved1.Id);
        Assert.NotEqual(Guid.Empty, saved2.Id);
        Assert.NotEqual(saved1.Id, saved2.Id);
        AssertSummaryFieldsEqual(newNowPlaying, saved1);
        Assert.Null(saved1.RuntimeMinutes);
        Assert.Null(saved1.LastSyncedAt);
        AssertSummaryFieldsEqual(newUpcomingWithNulls, saved2);
        Assert.Null(saved2.RuntimeMinutes);
        Assert.Null(saved2.LastSyncedAt);
    }

    [Fact]
    public async Task UpsertSummary_ShouldReturn0_WhenPassedNoMovies()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var db = fixture.CreateDbContext();
        var repository = new MovieRepository(db);

        var affected = await repository.UpsertSummary([], ct);

        Assert.Equal(0, affected);
    }

    [Fact]
    public async Task UpsertSummary_ShouldReturn0_WhenPassedMoviesThatAlreadyExistButDoNotNeedToBeUpdated()
    {
        var ct = TestContext.Current.CancellationToken;
        var createdAt = new DateTime(2026, 12, 10, 18, 0, 0, DateTimeKind.Utc);
        var existingPopulated = TestData.NewMovie(
            title: "Dune: Part Two",
            posterPath: "/dune2.jpg",
            overview: "Paul Atreides unites with the Fremen.",
            releaseDateUk: new DateOnly(2024, 3, 1),
            tmdbVoteAverage: 8.2M,
            tmdbVoteCount: 5400,
            createdAt: createdAt,
            isNowPlayingUk: true);
        var existingWithNulls = TestData.NewMovie(
            title: "Sparse Movie",
            posterPath: null,
            overview: null,
            releaseDateUk: null,
            tmdbVoteAverage: null,
            tmdbVoteCount: null,
            createdAt: createdAt,
            isNowPlayingUk: false);
        await fixture.Seed(movies: [existingPopulated, existingWithNulls]);
        var unchangedPopulated = TestData.NewMovie(
            title: existingPopulated.Title,
            posterPath: existingPopulated.PosterPath,
            id: Guid.Empty,
            tmdbId: existingPopulated.TmdbId,
            overview: existingPopulated.Overview,
            releaseDateUk: existingPopulated.ReleaseDateUk,
            tmdbVoteAverage: existingPopulated.TmdbVoteAverage,
            tmdbVoteCount: existingPopulated.TmdbVoteCount,
            createdAt: createdAt.AddDays(3),
            isNowPlayingUk: existingPopulated.IsNowPlayingUk);
        var unchangedWithNulls = TestData.NewMovie(
            title: existingWithNulls.Title,
            posterPath: null,
            id: Guid.Empty,
            tmdbId: existingWithNulls.TmdbId,
            overview: null,
            releaseDateUk: null,
            tmdbVoteAverage: null,
            tmdbVoteCount: null,
            createdAt: createdAt.AddDays(3),
            isNowPlayingUk: false);

        await using var db = fixture.CreateDbContext();
        var repository = new MovieRepository(db);

        var affected = await repository.UpsertSummary([unchangedPopulated, unchangedWithNulls], ct);

        Assert.Equal(0, affected);
        await using var verifyDb = fixture.CreateDbContext();
        var savedPopulated = await verifyDb.Movies.SingleAsync(m => m.TmdbId == existingPopulated.TmdbId, ct);
        var savedWithNulls = await verifyDb.Movies.SingleAsync(m => m.TmdbId == existingWithNulls.TmdbId, ct);
        Assert.Equal(existingPopulated.Id, savedPopulated.Id);
        Assert.Equal(createdAt, savedPopulated.CreatedAt);
        Assert.Equal(existingWithNulls.Id, savedWithNulls.Id);
        Assert.Equal(createdAt, savedWithNulls.CreatedAt);
    }

    [Fact]
    public async Task UpsertSummary_ShouldThrowOperationCanceledException_WhenCancellationTokenIsCancelled()
    {
        var ct = new CancellationToken(canceled: true);
        var movie = TestData.NewMovie("Cancelled Movie");
        await using var db = fixture.CreateDbContext();
        var repository = new MovieRepository(db);

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => repository.UpsertSummary([movie], ct));
    }

    [Fact]
    public async Task UpsertSummary_ShouldOnlyUpdateSummaryFields_WhenMovieHasBeenSynced()
    {
        var ct = TestContext.Current.CancellationToken;
        var createdAt = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
        var lastSyncedAt = new DateTime(2026, 12, 10, 12, 30, 0, DateTimeKind.Utc);
        var hydratedReleaseDate = new DateOnly(2026, 11, 20);
        var hydrated = TestData.NewMovie(
            title: "Old Title",
            posterPath: "/old.jpg",
            overview: "Old overview",
            releaseDateUk: hydratedReleaseDate,
            runtimeMinutes: 148,
            tmdbVoteAverage: 7.8M,
            tmdbVoteCount: 1200,
            createdAt: createdAt,
            lastSyncedAt: lastSyncedAt,
            isNowPlayingUk: false);
        await fixture.Seed(movies: [hydrated]);
        var incoming = TestData.NewMovie(
            title: "New Title",
            posterPath: "/new.jpg",
            id: Guid.Empty,
            tmdbId: hydrated.TmdbId,
            overview: "New overview",
            releaseDateUk: new DateOnly(2026, 11, 14),
            runtimeMinutes: 999,
            tmdbVoteAverage: 8.3M,
            tmdbVoteCount: 4500,
            createdAt: createdAt.AddDays(10),
            lastSyncedAt: lastSyncedAt.AddDays(5),
            isNowPlayingUk: true);

        await using var db = fixture.CreateDbContext();
        var repository = new MovieRepository(db);

        var affected = await repository.UpsertSummary([incoming], ct);

        Assert.Equal(1, affected);
        await using var verifyDb = fixture.CreateDbContext();
        var saved = await verifyDb.Movies.SingleAsync(m => m.TmdbId == hydrated.TmdbId, ct);
        AssertSummaryFieldsEqual(incoming, saved, checkReleaseDate: false);
        Assert.Equal(hydrated.Id, saved.Id);
        Assert.Equal(createdAt, saved.CreatedAt);
        Assert.Equal(hydratedReleaseDate, saved.ReleaseDateUk);
        Assert.Equal(148, saved.RuntimeMinutes);
        Assert.Equal(lastSyncedAt, saved.LastSyncedAt);
    }

    [Fact]
    public async Task UpsertSummary_ShouldDeduplicateAndPersistOnce_WhenPassedDuplicateTmdbIds()
    {
        var ct = TestContext.Current.CancellationToken;
        var firstTrueThenFalse = TestData.NewMovie(
            title: "Duplicate Movie One",
            posterPath: "/dup1.jpg",
            id: Guid.Empty,
            overview: "Overview 1",
            releaseDateUk: new DateOnly(2026, 12, 1),
            tmdbVoteAverage: 7.5M,
            tmdbVoteCount: 200,
            isNowPlayingUk: true);
        var duplicateOneFalse = TestData.NewMovie(
            title: "Duplicate Movie One",
            posterPath: "/dup1.jpg",
            id: Guid.Empty,
            tmdbId: firstTrueThenFalse.TmdbId,
            overview: "Overview 1",
            releaseDateUk: new DateOnly(2026, 12, 1),
            tmdbVoteAverage: 7.5M,
            tmdbVoteCount: 200,
            isNowPlayingUk: false);
        var firstFalseThenTrue = TestData.NewMovie(
            title: "Duplicate Movie Two",
            posterPath: "/dup2.jpg",
            id: Guid.Empty,
            overview: "Overview 2",
            releaseDateUk: new DateOnly(2026, 12, 5),
            tmdbVoteAverage: 8.0M,
            tmdbVoteCount: 300,
            isNowPlayingUk: false);
        var duplicateTwoTrue = TestData.NewMovie(
            title: "Duplicate Movie Two",
            posterPath: "/dup2.jpg",
            id: Guid.Empty,
            tmdbId: firstFalseThenTrue.TmdbId,
            overview: "Overview 2",
            releaseDateUk: new DateOnly(2026, 12, 5),
            tmdbVoteAverage: 8.0M,
            tmdbVoteCount: 300,
            isNowPlayingUk: true);

        await using var db = fixture.CreateDbContext();
        var repository = new MovieRepository(db);

        var affected = await repository.UpsertSummary(
            [firstTrueThenFalse, duplicateOneFalse, firstFalseThenTrue, duplicateTwoTrue],
            ct);

        Assert.Equal(2, affected);
        await using var verifyDb = fixture.CreateDbContext();
        var saved1 = await verifyDb.Movies.SingleAsync(m => m.TmdbId == firstTrueThenFalse.TmdbId, ct);
        var saved2 = await verifyDb.Movies.SingleAsync(m => m.TmdbId == firstFalseThenTrue.TmdbId, ct);
        Assert.NotEqual(Guid.Empty, saved1.Id);
        Assert.NotEqual(Guid.Empty, saved2.Id);
        Assert.True(saved1.IsNowPlayingUk);
        Assert.True(saved2.IsNowPlayingUk);
    }

    [Fact]
    public async Task UpsertSummary_ShouldOnlySetIsNowPlayingUkToTrue_WhenPassedMoviesWithBothTrueAndFalse()
    {
        var ct = TestContext.Current.CancellationToken;
        var alreadyPlaying = TestData.NewMovie(
            title: "Already Playing",
            posterPath: "/playing.jpg",
            overview: "In cinemas now",
            releaseDateUk: new DateOnly(2026, 12, 1),
            tmdbVoteAverage: 7.9M,
            tmdbVoteCount: 800,
            isNowPlayingUk: true);
        var notYetPlaying = TestData.NewMovie(
            title: "Just Released",
            posterPath: "/released.jpg",
            overview: "Newly in cinemas",
            releaseDateUk: new DateOnly(2026, 12, 15),
            tmdbVoteAverage: 8.1M,
            tmdbVoteCount: 400,
            isNowPlayingUk: false);
        await fixture.Seed(movies: [alreadyPlaying, notYetPlaying]);
        var incomingFalseForPlaying = TestData.NewMovie(
            title: alreadyPlaying.Title,
            posterPath: alreadyPlaying.PosterPath,
            id: Guid.Empty,
            tmdbId: alreadyPlaying.TmdbId,
            overview: alreadyPlaying.Overview,
            releaseDateUk: alreadyPlaying.ReleaseDateUk,
            tmdbVoteAverage: alreadyPlaying.TmdbVoteAverage,
            tmdbVoteCount: alreadyPlaying.TmdbVoteCount,
            isNowPlayingUk: false);
        var incomingTrueForNotPlaying = TestData.NewMovie(
            title: notYetPlaying.Title,
            posterPath: notYetPlaying.PosterPath,
            id: Guid.Empty,
            tmdbId: notYetPlaying.TmdbId,
            overview: notYetPlaying.Overview,
            releaseDateUk: notYetPlaying.ReleaseDateUk,
            tmdbVoteAverage: notYetPlaying.TmdbVoteAverage,
            tmdbVoteCount: notYetPlaying.TmdbVoteCount,
            isNowPlayingUk: true);

        await using var db = fixture.CreateDbContext();
        var repository = new MovieRepository(db);

        var affected = await repository.UpsertSummary(
            [incomingFalseForPlaying, incomingTrueForNotPlaying],
            ct);

        Assert.Equal(1, affected);
        await using var verifyDb = fixture.CreateDbContext();
        var savedAlreadyPlaying = await verifyDb.Movies.SingleAsync(m => m.TmdbId == alreadyPlaying.TmdbId, ct);
        var savedNotYetPlaying = await verifyDb.Movies.SingleAsync(m => m.TmdbId == notYetPlaying.TmdbId, ct);
        Assert.True(savedAlreadyPlaying.IsNowPlayingUk);
        Assert.True(savedNotYetPlaying.IsNowPlayingUk);
    }

    private static void AssertSummaryFieldsEqual(Movie expected, Movie actual, bool checkReleaseDate = true)
    {
        Assert.Equal(expected.TmdbId, actual.TmdbId);
        Assert.Equal(expected.Title, actual.Title);
        Assert.Equal(expected.Overview, actual.Overview);
        Assert.Equal(expected.PosterPath, actual.PosterPath);
        Assert.Equal(expected.TmdbVoteAverage, actual.TmdbVoteAverage);
        Assert.Equal(expected.TmdbVoteCount, actual.TmdbVoteCount);
        Assert.Equal(expected.IsNowPlayingUk, actual.IsNowPlayingUk);

        if (checkReleaseDate)
            Assert.Equal(expected.ReleaseDateUk, actual.ReleaseDateUk);
    }
}
