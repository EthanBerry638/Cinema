using Cinema.Api.DTOs;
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
            overview: "An insomniac office worker.",
            releaseDateUk: new DateOnly(1999, 11, 12),
            tmdbVoteAverage: 8.4M,
            tmdbVoteCount: 29000,
            isNowPlayingUk: true);
        var newUpcomingWithNulls = TestData.NewMovie(
            title: "Untitled Sci-Fi",
            posterPath: null,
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
        Assert.Equal(newNowPlaying.Id, saved1.Id);
        Assert.Equal(newUpcomingWithNulls.Id, saved2.Id);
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
            overview: "Overview 1",
            releaseDateUk: new DateOnly(2026, 12, 1),
            tmdbVoteAverage: 7.5M,
            tmdbVoteCount: 200,
            isNowPlayingUk: true);
        var duplicateOneFalse = TestData.NewMovie(
            title: "Duplicate Movie One",
            posterPath: "/dup1.jpg",
            tmdbId: firstTrueThenFalse.TmdbId,
            overview: "Overview 1",
            releaseDateUk: new DateOnly(2026, 12, 1),
            tmdbVoteAverage: 7.5M,
            tmdbVoteCount: 200,
            isNowPlayingUk: false);
        var firstFalseThenTrue = TestData.NewMovie(
            title: "Duplicate Movie Two",
            posterPath: "/dup2.jpg",
            overview: "Overview 2",
            releaseDateUk: new DateOnly(2026, 12, 5),
            tmdbVoteAverage: 8.0M,
            tmdbVoteCount: 300,
            isNowPlayingUk: false);
        var duplicateTwoTrue = TestData.NewMovie(
            title: "Duplicate Movie Two",
            posterPath: "/dup2.jpg",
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
            tmdbId: alreadyPlaying.TmdbId,
            overview: alreadyPlaying.Overview,
            releaseDateUk: alreadyPlaying.ReleaseDateUk,
            tmdbVoteAverage: alreadyPlaying.TmdbVoteAverage,
            tmdbVoteCount: alreadyPlaying.TmdbVoteCount,
            isNowPlayingUk: false);
        var incomingTrueForNotPlaying = TestData.NewMovie(
            title: notYetPlaying.Title,
            posterPath: notYetPlaying.PosterPath,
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

    [Fact]
    public async Task SyncNowPlaying_ShouldReturn0_WhenTmdbIdsIsEmpty()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var isolatedDb = await fixture.CreateIsolatedDatabase(ct);
        var currentlyPlaying = TestData.NewMovie("Currently Playing", isNowPlayingUk: true);
        var notPlaying = TestData.NewMovie("Not Playing", isNowPlayingUk: false);
        await isolatedDb.Seed(movies: [currentlyPlaying, notPlaying]);

        await using var db = isolatedDb.CreateDbContext();
        var repository = new MovieRepository(db);

        var affected = await repository.SyncNowPlaying(new HashSet<int>(), ct);

        Assert.Equal(0, affected);
        await using var verifyDb = isolatedDb.CreateDbContext();
        var savedPlaying = await verifyDb.Movies.SingleAsync(m => m.TmdbId == currentlyPlaying.TmdbId, ct);
        var savedNotPlaying = await verifyDb.Movies.SingleAsync(m => m.TmdbId == notPlaying.TmdbId, ct);
        Assert.True(savedPlaying.IsNowPlayingUk);
        Assert.False(savedNotPlaying.IsNowPlayingUk);
    }

    [Fact]
    public async Task SyncNowPlaying_ShouldReturn0_WhenFlagsAlreadyMatch()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var isolatedDb = await fixture.CreateIsolatedDatabase(ct);
        var playing1 = TestData.NewMovie("Playing One", isNowPlayingUk: true);
        var playing2 = TestData.NewMovie("Playing Two", isNowPlayingUk: true);
        var notPlaying = TestData.NewMovie("Not Playing", isNowPlayingUk: false);
        await isolatedDb.Seed(movies: [playing1, playing2, notPlaying]);

        await using var db = isolatedDb.CreateDbContext();
        var repository = new MovieRepository(db);

        var affected = await repository.SyncNowPlaying(
            new HashSet<int> { playing1.TmdbId, playing2.TmdbId },
            ct);

        Assert.Equal(0, affected);
        await using var verifyDb = isolatedDb.CreateDbContext();
        var savedPlaying1 = await verifyDb.Movies.SingleAsync(m => m.TmdbId == playing1.TmdbId, ct);
        var savedPlaying2 = await verifyDb.Movies.SingleAsync(m => m.TmdbId == playing2.TmdbId, ct);
        var savedNotPlaying = await verifyDb.Movies.SingleAsync(m => m.TmdbId == notPlaying.TmdbId, ct);
        Assert.True(savedPlaying1.IsNowPlayingUk);
        Assert.True(savedPlaying2.IsNowPlayingUk);
        Assert.False(savedNotPlaying.IsNowPlayingUk);
    }

    [Fact]
    public async Task SyncNowPlaying_ShouldSetNowPlayingToFalse_WhenMovieNotInIds()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var isolatedDb = await fixture.CreateIsolatedDatabase(ct);
        var lastSyncedAt = new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);
        var stillPlaying = TestData.NewMovie("Still Playing", isNowPlayingUk: true);
        var noLongerPlaying = TestData.NewMovie(
            title: "No Longer Playing",
            runtimeMinutes: 124,
            lastSyncedAt: lastSyncedAt,
            isNowPlayingUk: true);
        var alreadyNotPlaying = TestData.NewMovie("Already Not Playing", isNowPlayingUk: false);
        await isolatedDb.Seed(movies: [stillPlaying, noLongerPlaying, alreadyNotPlaying]);

        await using var db = isolatedDb.CreateDbContext();
        var repository = new MovieRepository(db);

        var affected = await repository.SyncNowPlaying(new HashSet<int> { stillPlaying.TmdbId }, ct);

        Assert.Equal(1, affected);
        await using var verifyDb = isolatedDb.CreateDbContext();
        var savedStillPlaying = await verifyDb.Movies.SingleAsync(m => m.TmdbId == stillPlaying.TmdbId, ct);
        var savedNoLongerPlaying = await verifyDb.Movies.SingleAsync(m => m.TmdbId == noLongerPlaying.TmdbId, ct);
        var savedAlreadyNotPlaying = await verifyDb.Movies.SingleAsync(m => m.TmdbId == alreadyNotPlaying.TmdbId, ct);
        Assert.True(savedStillPlaying.IsNowPlayingUk);
        Assert.False(savedNoLongerPlaying.IsNowPlayingUk);
        Assert.Equal("No Longer Playing", savedNoLongerPlaying.Title);
        Assert.Equal(124, savedNoLongerPlaying.RuntimeMinutes);
        Assert.Equal(lastSyncedAt, savedNoLongerPlaying.LastSyncedAt);
        Assert.False(savedAlreadyNotPlaying.IsNowPlayingUk);
    }

    [Fact]
    public async Task SyncNowPlaying_ShouldSetNowPlayingToTrue_WhenMovieIsNotPlaying()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var isolatedDb = await fixture.CreateIsolatedDatabase(ct);
        var alreadyPlaying = TestData.NewMovie("Already Playing", isNowPlayingUk: true);
        var newlyPlaying = TestData.NewMovie("Newly Playing", isNowPlayingUk: false);
        var staysNotPlaying = TestData.NewMovie("Stays Not Playing", isNowPlayingUk: false);
        await isolatedDb.Seed(movies: [alreadyPlaying, newlyPlaying, staysNotPlaying]);

        await using var db = isolatedDb.CreateDbContext();
        var repository = new MovieRepository(db);

        var affected = await repository.SyncNowPlaying(
            new HashSet<int> { alreadyPlaying.TmdbId, newlyPlaying.TmdbId },
            ct);

        Assert.Equal(1, affected);
        await using var verifyDb = isolatedDb.CreateDbContext();
        var savedAlreadyPlaying = await verifyDb.Movies.SingleAsync(m => m.TmdbId == alreadyPlaying.TmdbId, ct);
        var savedNewlyPlaying = await verifyDb.Movies.SingleAsync(m => m.TmdbId == newlyPlaying.TmdbId, ct);
        var savedStaysNotPlaying = await verifyDb.Movies.SingleAsync(m => m.TmdbId == staysNotPlaying.TmdbId, ct);
        Assert.True(savedAlreadyPlaying.IsNowPlayingUk);
        Assert.True(savedNewlyPlaying.IsNowPlayingUk);
        Assert.False(savedStaysNotPlaying.IsNowPlayingUk);
    }

    [Fact]
    public async Task SyncNowPlaying_ShouldIgnoreUnknownIds_WhenIdsDoNotExistInDb()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var isolatedDb = await fixture.CreateIsolatedDatabase(ct);
        var existingPlaying = TestData.NewMovie("Existing Playing", isNowPlayingUk: true);
        var existingNotPlaying = TestData.NewMovie("Existing Not Playing", isNowPlayingUk: false);
        var unknownTmdbId = TestData.NewMovie("Not Seeded").TmdbId;
        await isolatedDb.Seed(movies: [existingPlaying, existingNotPlaying]);

        await using var db = isolatedDb.CreateDbContext();
        var repository = new MovieRepository(db);

        var affected = await repository.SyncNowPlaying(
            new HashSet<int> { existingPlaying.TmdbId, unknownTmdbId },
            ct);

        Assert.Equal(0, affected);
        await using var verifyDb = isolatedDb.CreateDbContext();
        Assert.Equal(2, await verifyDb.Movies.CountAsync(ct));
        var savedPlaying = await verifyDb.Movies.SingleAsync(m => m.TmdbId == existingPlaying.TmdbId, ct);
        var savedNotPlaying = await verifyDb.Movies.SingleAsync(m => m.TmdbId == existingNotPlaying.TmdbId, ct);
        Assert.True(savedPlaying.IsNowPlayingUk);
        Assert.False(savedNotPlaying.IsNowPlayingUk);
    }

    [Fact]
    public async Task SyncNowPlaying_ShouldThrowOperationCanceledException_WhenTokenIsCancelled()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var isolatedDb = await fixture.CreateIsolatedDatabase(ct);
        var movie = TestData.NewMovie("Cancelled Movie", isNowPlayingUk: false);
        await isolatedDb.Seed(movies: [movie]);
        var cancelledCt = new CancellationToken(canceled: true);

        await using var db = isolatedDb.CreateDbContext();
        var repository = new MovieRepository(db);

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => repository.SyncNowPlaying(new HashSet<int> { movie.TmdbId }, cancelledCt));
    }

    [Fact]
    public async Task GetMovies_ShouldReturn3MoviesInCorrectOrder_When3MoviesAreAskedFor()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var isolatedDb = await fixture.CreateIsolatedDatabase(ct);
        var dune = TestData.NewMovie(
            title: "Dune",
            posterPath: "/dune.jpg",
            releaseDateUk: new DateOnly(2021, 10, 21),
            tmdbVoteAverage: 7.8M,
            tmdbVoteCount: 11200,
            isNowPlayingUk: true);
        var alien = TestData.NewMovie(
            title: "Alien",
            posterPath: "/alien.jpg",
            releaseDateUk: new DateOnly(1979, 9, 6),
            tmdbVoteAverage: 8.2M,
            tmdbVoteCount: 14500,
            isNowPlayingUk: false);
        var interstellar = TestData.NewMovie(
            title: "Interstellar",
            posterPath: "/interstellar.jpg",
            releaseDateUk: new DateOnly(2014, 11, 7),
            tmdbVoteAverage: 8.4M,
            tmdbVoteCount: 35000,
            isNowPlayingUk: false);
        var batman = TestData.NewMovie(
            title: "Batman",
            posterPath: null,
            releaseDateUk: null,
            tmdbVoteAverage: null,
            tmdbVoteCount: null,
            isNowPlayingUk: false);
        await isolatedDb.Seed(movies: [dune, interstellar, batman, alien]);

        await using var db = isolatedDb.CreateDbContext();
        var repository = new MovieRepository(db);

        var result = await repository.GetMovies(3, null, null, ct);

        Assert.Collection(result,
            first =>
            {
                Assert.Equal(alien.Id, first.Id);
                Assert.Equal(alien.Title, first.Title);
                Assert.Equal(alien.PosterPath, first.PosterPath);
                Assert.Equal(alien.ReleaseDateUk, first.ReleaseDateUk);
                Assert.Equal(alien.TmdbVoteAverage, first.TmdbVoteAverage);
                Assert.Equal(alien.TmdbVoteCount, first.TmdbVoteCount);
                Assert.Equal(alien.IsNowPlayingUk, first.IsNowPlayingUk);
            },
            second =>
            {
                Assert.Equal(batman.Id, second.Id);
                Assert.Equal(batman.Title, second.Title);
                Assert.Null(second.PosterPath);
                Assert.Null(second.ReleaseDateUk);
                Assert.Null(second.TmdbVoteAverage);
                Assert.Null(second.TmdbVoteCount);
                Assert.False(second.IsNowPlayingUk);
            },
            third =>
            {
                Assert.Equal(dune.Id, third.Id);
                Assert.Equal(dune.Title, third.Title);
                Assert.Equal(dune.PosterPath, third.PosterPath);
                Assert.Equal(dune.ReleaseDateUk, third.ReleaseDateUk);
                Assert.Equal(dune.TmdbVoteAverage, third.TmdbVoteAverage);
                Assert.Equal(dune.TmdbVoteCount, third.TmdbVoteCount);
                Assert.Equal(dune.IsNowPlayingUk, third.IsNowPlayingUk);
            });
    }

    [Fact]
    public async Task GetMovies_ShouldReturnNoMovies_WhenLimitIs0()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var isolatedDb = await fixture.CreateIsolatedDatabase(ct);
        var movie1 = TestData.NewMovie("Alien");
        var movie2 = TestData.NewMovie("Batman");
        await isolatedDb.Seed(movies: [movie1, movie2]);

        await using var db = isolatedDb.CreateDbContext();
        var repository = new MovieRepository(db);

        var result = await repository.GetMovies(0, null, null, ct);

        Assert.Empty(result);
    }

    [Fact]
    public async Task GetMovies_ShouldReturnNoMovies_WhenNoMoviesExist()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var isolatedDb = await fixture.CreateIsolatedDatabase(ct);

        await using var db = isolatedDb.CreateDbContext();
        var repository = new MovieRepository(db);

        var result = await repository.GetMovies(10, null, null, ct);

        Assert.Empty(result);
    }

    [Fact]
    public async Task GetMovies_ShouldTieBreakOnReleaseDate_WhenTitleIsIdentical()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var isolatedDb = await fixture.CreateIsolatedDatabase(ct);
        var older = TestData.NewMovie("Dune", releaseDateUk: new DateOnly(1984, 12, 14));
        var newer = TestData.NewMovie("Dune", releaseDateUk: new DateOnly(2021, 10, 21));
        var undated = TestData.NewMovie("Dune", releaseDateUk: null);
        await isolatedDb.Seed(movies: [undated, older, newer]);

        await using var db = isolatedDb.CreateDbContext();
        var repository = new MovieRepository(db);

        var result = await repository.GetMovies(3, null, null, ct);

        Assert.Equal([newer.Id, older.Id, undated.Id], result.Select(m => m.Id));
    }

    [Fact]
    public async Task GetMovies_ShouldTieBreakOnId_WhenTitleAndReleaseDateAreIdentical()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var isolatedDb = await fixture.CreateIsolatedDatabase(ct);
        var releaseDate = new DateOnly(2021, 10, 21);
        var movie1 = TestData.NewMovie(
            "Dune",
            id: Guid.Parse("00000000-0000-0000-0000-000000000001"),
            releaseDateUk: releaseDate);
        var movie2 = TestData.NewMovie(
            "Dune",
            id: Guid.Parse("00000000-0000-0000-0000-000000000002"),
            releaseDateUk: releaseDate);
        var movie3 = TestData.NewMovie(
            "Dune",
            id: Guid.Parse("00000000-0000-0000-0000-000000000003"),
            releaseDateUk: releaseDate);
        await isolatedDb.Seed(movies: [movie1, movie3, movie2]);

        await using var db = isolatedDb.CreateDbContext();
        var repository = new MovieRepository(db);

        var result = await repository.GetMovies(3, null, null, ct);

        Assert.Equal([movie3.Id, movie2.Id, movie1.Id], result.Select(m => m.Id));
    }

    [Fact]
    public async Task GetMovies_ShouldReturnNextPage_WhenCursorIsGiven()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var isolatedDb = await fixture.CreateIsolatedDatabase(ct);
        var alien = TestData.NewMovie("Alien", releaseDateUk: new DateOnly(1979, 9, 6));
        var batman = TestData.NewMovie("Batman", releaseDateUk: new DateOnly(1989, 8, 11));
        var casablanca = TestData.NewMovie("Casablanca", releaseDateUk: new DateOnly(1943, 1, 14));
        var dune = TestData.NewMovie("Dune", releaseDateUk: new DateOnly(2021, 10, 21));
        var exMachina = TestData.NewMovie("Ex Machina", releaseDateUk: new DateOnly(2015, 1, 21));
        await isolatedDb.Seed(movies: [dune, alien, exMachina, batman, casablanca]);

        await using var db = isolatedDb.CreateDbContext();
        var repository = new MovieRepository(db);

        var firstPage = await repository.GetMovies(2, null, null, ct);
        var last = firstPage.Last();
        var secondPage = await repository.GetMovies(
            2,
            new MovieCursor(last.Title, last.ReleaseDateUk, last.Id),
            null,
            ct);

        Assert.Equal([alien.Id, batman.Id], firstPage.Select(m => m.Id));
        Assert.Equal([casablanca.Id, dune.Id], secondPage.Select(m => m.Id));
    }

    [Fact]
    public async Task GetMovies_ShouldNotSkipPageBoundaries_WhenTitleIsIdentical()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var isolatedDb = await fixture.CreateIsolatedDatabase(ct);
        var newest = TestData.NewMovie("Dune", releaseDateUk: new DateOnly(2024, 3, 1));
        var middle = TestData.NewMovie("Dune", releaseDateUk: new DateOnly(2021, 10, 21));
        var oldest = TestData.NewMovie("Dune", releaseDateUk: new DateOnly(1984, 12, 14));
        var nextTitle = TestData.NewMovie("E.T.", releaseDateUk: new DateOnly(1982, 12, 9));
        await isolatedDb.Seed(movies: [oldest, nextTitle, newest, middle]);

        await using var db = isolatedDb.CreateDbContext();
        var repository = new MovieRepository(db);

        var firstPage = await repository.GetMovies(2, null, null, ct);
        var last = firstPage.Last();
        var secondPage = await repository.GetMovies(
            2,
            new MovieCursor(last.Title, last.ReleaseDateUk, last.Id),
            null,
            ct);

        Assert.Equal([newest.Id, middle.Id], firstPage.Select(m => m.Id));
        Assert.Equal([oldest.Id, nextTitle.Id], secondPage.Select(m => m.Id));
    }

    [Fact]
    public async Task GetMovies_ShouldNotSkipPageBoundaries_WhenTitleAndReleaseDateAreIdentical()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var isolatedDb = await fixture.CreateIsolatedDatabase(ct);
        var releaseDate = new DateOnly(2021, 10, 21);
        var movie1 = TestData.NewMovie(
            "Dune",
            id: Guid.Parse("00000000-0000-0000-0000-000000000001"),
            releaseDateUk: releaseDate);
        var movie2 = TestData.NewMovie(
            "Dune",
            id: Guid.Parse("00000000-0000-0000-0000-000000000002"),
            releaseDateUk: releaseDate);
        var movie3 = TestData.NewMovie(
            "Dune",
            id: Guid.Parse("00000000-0000-0000-0000-000000000003"),
            releaseDateUk: releaseDate);
        var nextTitle = TestData.NewMovie("E.T.", releaseDateUk: new DateOnly(1982, 12, 9));
        await isolatedDb.Seed(movies: [movie1, nextTitle, movie3, movie2]);

        await using var db = isolatedDb.CreateDbContext();
        var repository = new MovieRepository(db);

        var firstPage = await repository.GetMovies(2, null, null, ct);
        var last = firstPage.Last();
        var secondPage = await repository.GetMovies(
            2,
            new MovieCursor(last.Title, last.ReleaseDateUk, last.Id),
            null,
            ct);

        Assert.Equal([movie3.Id, movie2.Id], firstPage.Select(m => m.Id));
        Assert.Equal([movie1.Id, nextTitle.Id], secondPage.Select(m => m.Id));
    }

    [Fact]
    public async Task GetMovies_ShouldNotSkipPageBoundaries_WhenPageBoundaryTransitionsFromDatedToNullReleaseDate()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var isolatedDb = await fixture.CreateIsolatedDatabase(ct);
        var newer = TestData.NewMovie("Dune", releaseDateUk: new DateOnly(2024, 3, 1));
        var older = TestData.NewMovie("Dune", releaseDateUk: new DateOnly(2021, 10, 21));
        var undated = TestData.NewMovie("Dune", releaseDateUk: null);
        var nextTitle = TestData.NewMovie("E.T.", releaseDateUk: new DateOnly(1982, 12, 9));
        await isolatedDb.Seed(movies: [undated, older, nextTitle, newer]);

        await using var db = isolatedDb.CreateDbContext();
        var repository = new MovieRepository(db);

        var firstPage = await repository.GetMovies(2, null, null, ct);
        var last = firstPage.Last();
        var secondPage = await repository.GetMovies(
            2,
            new MovieCursor(last.Title, last.ReleaseDateUk, last.Id),
            null,
            ct);

        Assert.Equal([newer.Id, older.Id], firstPage.Select(m => m.Id));
        Assert.Equal([undated.Id, nextTitle.Id], secondPage.Select(m => m.Id));
    }

    [Fact]
    public async Task GetMovies_ShouldNotSkipPageBoundaries_WhenPageBoundaryHasSameTitleAndNullReleaseDate()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var isolatedDb = await fixture.CreateIsolatedDatabase(ct);
        var dated = TestData.NewMovie("Dune", releaseDateUk: new DateOnly(2021, 10, 21));
        var undated1 = TestData.NewMovie(
            "Dune",
            id: Guid.Parse("00000000-0000-0000-0000-000000000001"),
            releaseDateUk: null);
        var undated2 = TestData.NewMovie(
            "Dune",
            id: Guid.Parse("00000000-0000-0000-0000-000000000002"),
            releaseDateUk: null);
        var undated3 = TestData.NewMovie(
            "Dune",
            id: Guid.Parse("00000000-0000-0000-0000-000000000003"),
            releaseDateUk: null);
        var nextTitle = TestData.NewMovie("E.T.", releaseDateUk: new DateOnly(1982, 12, 9));
        await isolatedDb.Seed(movies: [undated1, nextTitle, undated3, dated, undated2]);

        await using var db = isolatedDb.CreateDbContext();
        var repository = new MovieRepository(db);

        var firstPage = await repository.GetMovies(2, null, null, ct);
        var last = firstPage.Last();
        var secondPage = await repository.GetMovies(
            3,
            new MovieCursor(last.Title, last.ReleaseDateUk, last.Id),
            null,
            ct);

        Assert.Equal([dated.Id, undated3.Id], firstPage.Select(m => m.Id));
        Assert.Equal([undated2.Id, undated1.Id, nextTitle.Id], secondPage.Select(m => m.Id));
    }

    [Fact]
    public async Task GetMovies_ShouldReturnEmpty_WhenCursorIsAtLastMovie()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var isolatedDb = await fixture.CreateIsolatedDatabase(ct);
        var alien = TestData.NewMovie("Alien", releaseDateUk: new DateOnly(1979, 9, 6));
        var batman = TestData.NewMovie("Batman", releaseDateUk: new DateOnly(1989, 8, 11));
        await isolatedDb.Seed(movies: [batman, alien]);

        await using var db = isolatedDb.CreateDbContext();
        var repository = new MovieRepository(db);

        var firstPage = await repository.GetMovies(2, null, null, ct);
        var last = firstPage.Last();
        var secondPage = await repository.GetMovies(
            2,
            new MovieCursor(last.Title, last.ReleaseDateUk, last.Id),
            null,
            ct);

        Assert.Empty(secondPage);
    }

    [Fact]
    public async Task GetMovies_ShouldFindMoviesFittingSearchTerm_WhenSearchIsNotNull()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var isolatedDb = await fixture.CreateIsolatedDatabase(ct);
        var afterDark = TestData.NewMovie("After dark");
        var darkWaters = TestData.NewMovie("Dark Waters");
        var dune = TestData.NewMovie("Dune");
        var theDarkKnight = TestData.NewMovie("The Dark Knight");
        await isolatedDb.Seed(movies: [theDarkKnight, dune, darkWaters, afterDark]);

        await using var db = isolatedDb.CreateDbContext();
        var repository = new MovieRepository(db);

        var result = await repository.GetMovies(10, null, "dArK", ct);

        Assert.Equal([afterDark.Id, darkWaters.Id, theDarkKnight.Id], result.Select(m => m.Id));
    }

    [Fact]
    public async Task GetMovies_ShouldReturnEmpty_WhenSearchIsNotNullAndNoMoviesMatchSearchTerm()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var isolatedDb = await fixture.CreateIsolatedDatabase(ct);
        var alien = TestData.NewMovie("Alien");
        var batman = TestData.NewMovie("Batman");
        await isolatedDb.Seed(movies: [alien, batman]);

        await using var db = isolatedDb.CreateDbContext();
        var repository = new MovieRepository(db);

        var result = await repository.GetMovies(10, null, "Zebra", ct);

        Assert.Empty(result);
    }

    [Fact]
    public async Task GetMovies_ShouldTreatWildcardCharactersLiterally_WhenSearchContainsLikeMetacharacters()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var isolatedDb = await fixture.CreateIsolatedDatabase(ct);
        var percentMatch = TestData.NewMovie("100% Wolf");
        var percentFalsePositive = TestData.NewMovie("1000 Ways");
        var underscoreMatch = TestData.NewMovie("Spider_Man");
        var underscoreFalsePositive = TestData.NewMovie("SpiderXMan");
        var backslashMatch = TestData.NewMovie(@"AC\DC Live");
        var backslashFalsePositive = TestData.NewMovie("ACDC Live");
        await isolatedDb.Seed(movies:
        [
            percentMatch,
            percentFalsePositive,
            underscoreMatch,
            underscoreFalsePositive,
            backslashMatch,
            backslashFalsePositive
        ]);

        await using var db = isolatedDb.CreateDbContext();
        var repository = new MovieRepository(db);

        var percentResult = await repository.GetMovies(10, null, "100%", ct);
        var underscoreResult = await repository.GetMovies(10, null, "Spider_Man", ct);
        var backslashResult = await repository.GetMovies(10, null, @"AC\DC", ct);

        Assert.Equal(percentMatch.Id, Assert.Single(percentResult).Id);
        Assert.Equal(underscoreMatch.Id, Assert.Single(underscoreResult).Id);
        Assert.Equal(backslashMatch.Id, Assert.Single(backslashResult).Id);
    }

    [Fact]
    public async Task GetMovies_ShouldPaginateMatchingMovies_WhenCursorAndSearchAreBothGiven()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var isolatedDb = await fixture.CreateIsolatedDatabase(ct);
        var alphaStar = TestData.NewMovie("Alpha Star", releaseDateUk: new DateOnly(2020, 1, 1));
        var betaMovie = TestData.NewMovie("Beta Movie", releaseDateUk: new DateOnly(2021, 1, 1));
        var charlieStar = TestData.NewMovie("Charlie Star", releaseDateUk: new DateOnly(2022, 1, 1));
        var deltaMovie = TestData.NewMovie("Delta Movie", releaseDateUk: new DateOnly(2023, 1, 1));
        var echoStar = TestData.NewMovie("Echo Star", releaseDateUk: new DateOnly(2024, 1, 1));
        await isolatedDb.Seed(movies: [echoStar, betaMovie, alphaStar, deltaMovie, charlieStar]);

        await using var db = isolatedDb.CreateDbContext();
        var repository = new MovieRepository(db);

        var firstPage = await repository.GetMovies(2, null, "star", ct);
        var last = firstPage.Last();
        var secondPage = await repository.GetMovies(
            2,
            new MovieCursor(last.Title, last.ReleaseDateUk, last.Id),
            "star",
            ct);

        Assert.Equal([alphaStar.Id, charlieStar.Id], firstPage.Select(m => m.Id));
        Assert.Equal([echoStar.Id], secondPage.Select(m => m.Id));
    }

    [Fact]
    public async Task GetMovies_ShouldThrowOperationCanceledException_WhenTokenIsCancelled()
    {
        var ct = new CancellationToken(canceled: true);
        await using var db = fixture.CreateDbContext();
        var repository = new MovieRepository(db);

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => repository.GetMovies(10, null, null, ct));
    }

    [Fact]
    public async Task GetMovie_ShouldReturnMovie_WhenMovieExists()
    {
        var ct = TestContext.Current.CancellationToken;
        var target = TestData.NewMovie(
            title: "Dune: Part Two",
            posterPath: "/dune2.jpg",
            overview: "Paul Atreides unites with the Fremen.",
            releaseDateUk: new DateOnly(2024, 3, 1),
            runtimeMinutes: 166,
            tmdbVoteAverage: 8.2M,
            tmdbVoteCount: 5400,
            isNowPlayingUk: true);
        var other = TestData.NewMovie("Alien", posterPath: "/alien.jpg");
        await fixture.Seed(movies: [target, other]);

        await using var db = fixture.CreateDbContext();
        var repository = new MovieRepository(db);

        var result = await repository.GetMovie(target.Id, ct);

        Assert.NotNull(result);
        AssertDetailsEqual(target, result);
    }

    [Fact]
    public async Task GetMovie_ShouldReturnMovieWithNullOptionalFields_WhenOptionalFieldsAreNull()
    {
        var ct = TestContext.Current.CancellationToken;
        var movie = TestData.NewMovie(
            title: "Untitled Sci-Fi",
            posterPath: null,
            overview: null,
            releaseDateUk: null,
            runtimeMinutes: null,
            tmdbVoteAverage: null,
            tmdbVoteCount: null,
            isNowPlayingUk: false);
        await fixture.Seed(movies: [movie]);

        await using var db = fixture.CreateDbContext();
        var repository = new MovieRepository(db);

        var result = await repository.GetMovie(movie.Id, ct);

        Assert.NotNull(result);
        AssertDetailsEqual(movie, result);
    }

    [Fact]
    public async Task GetMovie_ShouldReturnNull_WhenMovieDoesNotExist()
    {
        var ct = TestContext.Current.CancellationToken;
        var existing = TestData.NewMovie("Dune");
        await fixture.Seed(movies: [existing]);

        await using var db = fixture.CreateDbContext();
        var repository = new MovieRepository(db);

        var result = await repository.GetMovie(Guid.NewGuid(), ct);

        Assert.Null(result);
    }

    [Fact]
    public async Task GetMovie_ShouldThrowOperationCanceledException_WhenTokenIsCancelled()
    {
        var ct = new CancellationToken(canceled: true);
        await using var db = fixture.CreateDbContext();
        var repository = new MovieRepository(db);

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => repository.GetMovie(Guid.NewGuid(), ct));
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

    private static void AssertDetailsEqual(Movie expected, MovieDetails actual)
    {
        Assert.Equal(expected.Id, actual.Id);
        Assert.Equal(expected.Title, actual.Title);
        Assert.Equal(expected.Overview, actual.Overview);
        Assert.Equal(expected.PosterPath, actual.PosterPath);
        Assert.Equal(expected.ReleaseDateUk, actual.ReleaseDateUk);
        Assert.Equal(expected.RuntimeMinutes, actual.RuntimeMinutes);
        Assert.Equal(expected.TmdbVoteAverage, actual.TmdbVoteAverage);
        Assert.Equal(expected.TmdbVoteCount, actual.TmdbVoteCount);
        Assert.Equal(expected.IsNowPlayingUk, actual.IsNowPlayingUk);
    }
}
