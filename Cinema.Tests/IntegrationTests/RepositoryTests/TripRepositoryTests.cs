using Cinema.DTOs;
using Cinema.Models;
using Cinema.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Cinema.Tests.IntegrationTests.RepositoryTests;

public sealed class TripRepositoryTests(PostgresFixture fixture)
{
    [Fact]
    public async Task MyTrips_ShouldReturnTripsNewestFirst_WhenUserHasTrips()
    {
        var user = TestData.NewUser();
        var otherUser = TestData.NewUser();
        var firstMovie = TestData.NewMovie("First Movie", "/first.jpg");
        var secondMovie = TestData.NewMovie("Second Movie", "/second.jpg");
        var olderTrip = TestData.NewTrip(user.Id, firstMovie.Id, DateTime.UtcNow.AddDays(-7), Format.Dolby);
        var newerTrip = TestData.NewTrip(user.Id, secondMovie.Id, DateTime.UtcNow.AddDays(-1), Format.FourDx);
        var someoneElsesTrip = TestData.NewTrip(otherUser.Id, firstMovie.Id, DateTime.UtcNow);
        await fixture.Seed(
            users: [user, otherUser],
            movies: [firstMovie, secondMovie],
            trips: [olderTrip, newerTrip, someoneElsesTrip]);

        await using var db = fixture.CreateDbContext();
        var repository = new TripRepository(db);

        var result = await repository.MyTrips(user.Id, 3, null, TestContext.Current.CancellationToken);

        Assert.Equal([newerTrip.Id, olderTrip.Id], result.Select(t => t.Id));

        Assert.Collection(result,
            newest =>
            {
                Assert.Equal(secondMovie.Id, newest.MovieId);
                Assert.Equal(secondMovie.Title, newest.Title);
                Assert.Equal(secondMovie.PosterPath, newest.PosterPath);
                Assert.Equal(newerTrip.CinemaName, newest.CinemaName);
                Assert.Equal(newerTrip.Format, newest.Format);
            },
            oldest =>
            {
                Assert.Equal(firstMovie.Id, oldest.MovieId);
                Assert.Equal(firstMovie.Title, oldest.Title);
                Assert.Equal(firstMovie.PosterPath, oldest.PosterPath);
                Assert.Equal(olderTrip.CinemaName, oldest.CinemaName);
                Assert.Equal(olderTrip.Format, oldest.Format);
            });
    }

    [Fact]
    public async Task MyTrips_ShouldReturnNoTrips_WhenUserHasNoTrips()
    {
        var user = TestData.NewUser();
        var otherUser = TestData.NewUser();
        var movie = TestData.NewMovie("Test Movie Title");
        var someoneElsesTrip = TestData.NewTrip(otherUser.Id, movie.Id, DateTime.UtcNow);
        await fixture.Seed(
            users: [user, otherUser],
            movies: [movie],
            trips: [someoneElsesTrip]);

        await using var db = fixture.CreateDbContext();
        var repository = new TripRepository(db);

        var result = await repository.MyTrips(user.Id, 1, null, TestContext.Current.CancellationToken);

        Assert.Empty(result);
    }

    [Fact]
    public async Task MyTrips_ShouldThrowOperationCanceled_WhenCancellationTokenIsCancelled()
    {
        var ct = new CancellationToken(canceled: true);
        await using var db = fixture.CreateDbContext();
        var repository = new TripRepository(db);

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => repository.MyTrips(Guid.NewGuid(), 1, null, ct));
    }

    [Fact]
    public async Task MyTrips_ShouldOrderByCreatedAtDescending_WhenWatchedAtIsEqual()
    {
        var watchedAt = DateTime.UtcNow.AddDays(-1);
        var user = TestData.NewUser();
        var movie = TestData.NewMovie("Test Movie");
        var yesterdaysTrip1 = TestData.NewTrip(user.Id, movie.Id, watchedAt, createdAt: DateTime.UtcNow);
        var yesterdaysTrip2 = TestData.NewTrip(user.Id, movie.Id, watchedAt, createdAt: DateTime.UtcNow.AddDays(-1));
        var yesterdaysTrip3 = TestData.NewTrip(user.Id, movie.Id, watchedAt, createdAt: DateTime.UtcNow.AddDays(-3));
        await fixture.Seed(
            users: [user],
            movies: [movie],
            trips: [yesterdaysTrip3, yesterdaysTrip1, yesterdaysTrip2]);

        await using var db = fixture.CreateDbContext();
        var repository = new TripRepository(db);

        var result = await repository.MyTrips(user.Id, 3, null, TestContext.Current.CancellationToken);

        Assert.Equal([yesterdaysTrip1.Id, yesterdaysTrip2.Id, yesterdaysTrip3.Id], result.Select(t => t.Id));
    }

    [Fact]
    public async Task MyTrips_ShouldReturn2MostRecentTrips_WhenOnly2TripsAreAskedFor()
    {
        var user = TestData.NewUser();
        var movie = TestData.NewMovie("Test Movie");
        var trip1 = TestData.NewTrip(user.Id, movie.Id, DateTime.UtcNow.AddDays(-1));
        var trip2 = TestData.NewTrip(user.Id, movie.Id, DateTime.UtcNow.AddDays(-3));
        var trip3 = TestData.NewTrip(user.Id, movie.Id, DateTime.UtcNow.AddDays(-5));
        await fixture.Seed(
            users: [user],
            movies: [movie],
            trips: [trip1, trip2, trip3]);

        await using var db = fixture.CreateDbContext();
        var repository = new TripRepository(db);

        var result = await repository.MyTrips(user.Id, 2, null, TestContext.Current.CancellationToken);

        Assert.Equal([trip1.Id, trip2.Id], result.Select(t => t.Id));
    }

    [Fact]
    public async Task MyTrips_ShouldReturnNextPage_WhenCursorIsGiven()
    {
        var ct = TestContext.Current.CancellationToken;
        var user = TestData.NewUser();
        var movie = TestData.NewMovie("Test Movie");
        var trip1 = TestData.NewTrip(user.Id, movie.Id, DateTime.UtcNow.AddDays(-1));
        var trip2 = TestData.NewTrip(user.Id, movie.Id, DateTime.UtcNow.AddDays(-2));
        var trip3 = TestData.NewTrip(user.Id, movie.Id, DateTime.UtcNow.AddDays(-3));
        var trip4 = TestData.NewTrip(user.Id, movie.Id, DateTime.UtcNow.AddDays(-4));
        var trip5 = TestData.NewTrip(user.Id, movie.Id, DateTime.UtcNow.AddDays(-5));
        await fixture.Seed(
            users: [user],
            movies: [movie],
            trips: [trip1, trip2, trip3, trip4, trip5]);

        await using var db = fixture.CreateDbContext();
        var repository = new TripRepository(db);

        var firstPage = await repository.MyTrips(user.Id, 2, null, ct);
        var last = firstPage.Last();
        var secondPage = await repository.MyTrips(
            user.Id, 2, new TripCursor(last.WatchedAt, last.CreatedAt, last.Id), ct);

        Assert.Equal([trip1.Id, trip2.Id], firstPage.Select(t => t.Id));
        Assert.Equal([trip3.Id, trip4.Id], secondPage.Select(t => t.Id));
    }

    [Fact]
    public async Task MyTrips_ShouldNotSkipTrips_WhenPageBoundaryHasSameWatchedAt()
    {
        var ct = TestContext.Current.CancellationToken;
        var watchedAt = DateTime.UtcNow.AddDays(-1);
        var user = TestData.NewUser();
        var movie = TestData.NewMovie("Test Movie");
        var yesterdaysTrip1 = TestData.NewTrip(user.Id, movie.Id, watchedAt, createdAt: DateTime.UtcNow);
        var yesterdaysTrip2 = TestData.NewTrip(user.Id, movie.Id, watchedAt, createdAt: DateTime.UtcNow.AddDays(-1));
        var yesterdaysTrip3 = TestData.NewTrip(user.Id, movie.Id, watchedAt, createdAt: DateTime.UtcNow.AddDays(-3));
        await fixture.Seed(
            users: [user],
            movies: [movie],
            trips: [yesterdaysTrip3, yesterdaysTrip1, yesterdaysTrip2]);

        await using var db = fixture.CreateDbContext();
        var repository = new TripRepository(db);

        var firstPage = await repository.MyTrips(user.Id, 2, null, ct);
        var last = firstPage.Last();
        var secondPage = await repository.MyTrips(
            user.Id, 2, new TripCursor(last.WatchedAt, last.CreatedAt, last.Id), ct);

        Assert.Equal([yesterdaysTrip1.Id, yesterdaysTrip2.Id], firstPage.Select(t => t.Id));
        Assert.Equal([yesterdaysTrip3.Id], secondPage.Select(t => t.Id));
    }

    [Fact]
    public async Task MyTrips_ShouldNotSkipTrips_WhenPageBoundaryHasSameWatchedAtAndCreatedAt()
    {
        var ct = TestContext.Current.CancellationToken;
        var watchedAt = DateTime.UtcNow.AddDays(-1);
        var createdAt = DateTime.UtcNow.AddDays(-1);
        var user = TestData.NewUser();
        var movie = TestData.NewMovie("Test Movie");
        var yesterdaysTrip1 = TestData.NewTrip(user.Id, movie.Id, watchedAt, createdAt: createdAt,
            id: Guid.Parse("00000000-0000-0000-0000-000000000003"));
        var yesterdaysTrip2 = TestData.NewTrip(user.Id, movie.Id, watchedAt, createdAt: createdAt,
            id: Guid.Parse("00000000-0000-0000-0000-000000000002"));
        var yesterdaysTrip3 = TestData.NewTrip(user.Id, movie.Id, watchedAt, createdAt: createdAt,
            id: Guid.Parse("00000000-0000-0000-0000-000000000001"));
        await fixture.Seed(
            users: [user],
            movies: [movie],
            trips: [yesterdaysTrip3, yesterdaysTrip1, yesterdaysTrip2]);

        await using var db = fixture.CreateDbContext();
        var repository = new TripRepository(db);

        var firstPage = await repository.MyTrips(user.Id, 2, null, ct);
        var last = firstPage.Last();
        var secondPage = await repository.MyTrips(
            user.Id, 2, new TripCursor(last.WatchedAt, last.CreatedAt, last.Id), ct);

        Assert.Equal([yesterdaysTrip1.Id, yesterdaysTrip2.Id], firstPage.Select(t => t.Id));
        Assert.Equal([yesterdaysTrip3.Id], secondPage.Select(t => t.Id));
    }

    [Fact]
    public async Task MyTrips_ShouldReturnEmpty_WhenCursorIsAtLastTrip()
    {
        var ct = TestContext.Current.CancellationToken;
        var user = TestData.NewUser();
        var movie = TestData.NewMovie("Test Movie");
        var trip1 = TestData.NewTrip(user.Id, movie.Id, DateTime.UtcNow.AddDays(-1));
        var trip2 = TestData.NewTrip(user.Id, movie.Id, DateTime.UtcNow.AddDays(-2));
        await fixture.Seed(
            users: [user],
            movies: [movie],
            trips: [trip1, trip2]);

        await using var db = fixture.CreateDbContext();
        var repository = new TripRepository(db);

        var firstPage = await repository.MyTrips(user.Id, 2, null, ct);
        var last = firstPage.Last();
        var secondPage = await repository.MyTrips(
            user.Id, 2, new TripCursor(last.WatchedAt, last.CreatedAt, last.Id), ct);

        Assert.Empty(secondPage);
    }

    [Fact]
    public async Task GetTrip_ShouldReturnNull_WhenNoTripFound()
    {
        var ct = TestContext.Current.CancellationToken;
        var user = TestData.NewUser();
        var movie = TestData.NewMovie("Test Movie");
        var trip = TestData.NewTrip(user.Id, movie.Id, DateTime.UtcNow.AddDays(-1));
        await fixture.Seed(
            users: [user],
            movies: [movie],
            trips: [trip]);

        await using var db = fixture.CreateDbContext();
        var repository = new TripRepository(db);

        var result = await repository.GetTrip(userId: user.Id, tripId: Guid.NewGuid(), ct);

        Assert.Null(result);
    }

    [Fact]
    public async Task GetTrip_ShouldReturnTrip_WhenTripFound()
    {
        var ct = TestContext.Current.CancellationToken;
        var watchedAt = new DateTime(2026, 12, 12, 19, 30, 0, DateTimeKind.Utc);
        var createdAt = new DateTime(2026, 12, 12, 20, 0, 0, DateTimeKind.Utc);
        var user = TestData.NewUser();
        var movie = TestData.NewMovie("Test Movie", "/poster.jpg");
        var trip = TestData.NewTrip(
            user.Id,
            movie.Id,
            watchedAt,
            format: Format.Imax,
            createdAt: createdAt,
            pricePaid: 14.50M,
            notes: "Great seats");
        await fixture.Seed(
            users: [user],
            movies: [movie],
            trips: [trip]);

        await using var db = fixture.CreateDbContext();
        var repository = new TripRepository(db);

        var result = await repository.GetTrip(userId: user.Id, tripId: trip.Id, ct);

        Assert.NotNull(result);
        Assert.Equal(trip.Id, result.Id);
        Assert.Equal(movie.Id, result.MovieId);
        Assert.Equal(movie.Title, result.Title);
        Assert.Equal(movie.PosterPath, result.PosterPath);
        Assert.Equal(trip.WatchedAt, result.WatchedAt);
        Assert.Equal(trip.CinemaName, result.CinemaName);
        Assert.Equal(trip.Format, result.Format);
        Assert.Equal(trip.PricePaid, result.PricePaid);
        Assert.Equal(trip.Notes, result.Notes);
        Assert.Equal(trip.CreatedAt, result.CreatedAt);
    }

    [Fact]
    public async Task GetTrip_ShouldReturnNull_WhenTripBelongsToAnotherUser()
    {
        var ct = TestContext.Current.CancellationToken;
        var userWithTrip = TestData.NewUser();
        var userWithoutTrip = TestData.NewUser();
        var movie = TestData.NewMovie("Test Movie");
        var trip = TestData.NewTrip(userWithTrip.Id, movie.Id, DateTime.UtcNow.AddDays(-1));
        await fixture.Seed(
            users: [userWithTrip, userWithoutTrip],
            movies: [movie],
            trips: [trip]);

        await using var db = fixture.CreateDbContext();
        var repository = new TripRepository(db);

        var result = await repository.GetTrip(userId: userWithoutTrip.Id, tripId: trip.Id, ct);

        Assert.Null(result);
    }

    [Fact]
    public async Task GetTrip_ShouldThrowOperationCanceled_WhenCancellationTokenIsCancelled()
    {
        var ct = new CancellationToken(canceled: true);
        await using var db = fixture.CreateDbContext();
        var repository = new TripRepository(db);

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => repository.GetTrip(userId: Guid.NewGuid(), tripId: Guid.NewGuid(), ct));
    }

    [Fact]
    public async Task CreateTrip_ShouldPersistTripAndReturnSummary_WhenMovieExists()
    {
        var ct = TestContext.Current.CancellationToken;
        var watchedAt = new DateTime(2026, 12, 12, 19, 30, 0, DateTimeKind.Utc);
        var createdAt = new DateTime(2026, 12, 12, 20, 0, 0, DateTimeKind.Utc);
        var user = TestData.NewUser();
        var movie = TestData.NewMovie("Test Movie", "/poster.jpg");
        var trip = TestData.NewTrip(
            user.Id,
            movie.Id,
            watchedAt,
            format: Format.Imax,
            createdAt: createdAt,
            pricePaid: 14.50M,
            notes: "Great seats");
        await fixture.Seed(
            users: [user],
            movies: [movie]);

        await using var db = fixture.CreateDbContext();
        var repository = new TripRepository(db);

        var result = await repository.CreateTrip(trip, ct);

        Assert.NotNull(result);
        Assert.Equal(trip.Id, result.Id);
        Assert.Equal(movie.Id, result.MovieId);
        Assert.Equal(movie.Title, result.Title);
        Assert.Equal(movie.PosterPath, result.PosterPath);
        Assert.Equal(trip.WatchedAt, result.WatchedAt);
        Assert.Equal(trip.CinemaName, result.CinemaName);
        Assert.Equal(trip.Format, result.Format);
        Assert.Equal(trip.PricePaid, result.PricePaid);
        Assert.Equal(trip.Notes, result.Notes);
        Assert.Equal(trip.CreatedAt, result.CreatedAt);

        await using var verifyDb = fixture.CreateDbContext();
        var saved = await verifyDb.Trips.SingleOrDefaultAsync(t => t.Id == trip.Id, ct);
        Assert.NotNull(saved);
        Assert.Equal(user.Id, saved.UserId);
        Assert.Equal(movie.Id, saved.MovieId);
        Assert.Equal(trip.WatchedAt, saved.WatchedAt);
        Assert.Equal(trip.CinemaName, saved.CinemaName);
        Assert.Equal(trip.Format, saved.Format);
        Assert.Equal(trip.PricePaid, saved.PricePaid);
        Assert.Equal(trip.Notes, saved.Notes);
        Assert.Equal(trip.CreatedAt, saved.CreatedAt);
    }

    [Fact]
    public async Task CreateTrip_ShouldReturnNullAndNotPersistTrip_WhenMovieDoesNotExist()
    {
        var ct = TestContext.Current.CancellationToken;
        var user = TestData.NewUser();
        var trip = TestData.NewTrip(user.Id, Guid.NewGuid(), DateTime.UtcNow);
        await fixture.Seed(users: [user]);

        await using var db = fixture.CreateDbContext();
        var repository = new TripRepository(db);

        var result = await repository.CreateTrip(trip, ct);

        Assert.Null(result);
        await using var verifyDb = fixture.CreateDbContext();
        Assert.False(await verifyDb.Trips.AnyAsync(t => t.Id == trip.Id, ct));
    }

    [Fact]
    public async Task CreateTrip_ShouldThrowOperationCanceled_WhenCancellationTokenIsCancelled()
    {
        var ct = new CancellationToken(canceled: true);
        var trip = TestData.NewTrip(Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow);
        await using var db = fixture.CreateDbContext();
        var repository = new TripRepository(db);

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => repository.CreateTrip(trip, ct));
    }

    [Fact]
    public async Task DeleteTrip_ShouldReturnFalse_WhenTripDoesNotExist()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var db = fixture.CreateDbContext();
        var repository = new TripRepository(db);

        var result = await repository.DeleteTrip(userId: Guid.NewGuid(), tripId: Guid.NewGuid(), ct);

        Assert.False(result);
    }

    [Fact]
    public async Task DeleteTrip_ShouldReturnFalse_WhenTripBelongsToAnotherUser()
    {
        var ct = TestContext.Current.CancellationToken;
        var userWithTrip = TestData.NewUser();
        var userWithoutTrip = TestData.NewUser();
        var movie = TestData.NewMovie("Test Movie");
        var trip = TestData.NewTrip(userWithTrip.Id, movie.Id, DateTime.UtcNow);
        await fixture.Seed(
            users: [userWithTrip, userWithoutTrip],
            movies: [movie],
            trips: [trip]);

        await using var db = fixture.CreateDbContext();
        var repository = new TripRepository(db);

        var result = await repository.DeleteTrip(userId: userWithoutTrip.Id, tripId: trip.Id, ct);

        Assert.False(result);
        await using var verifyDb = fixture.CreateDbContext();
        Assert.True(await verifyDb.Trips.AnyAsync(t => t.Id == trip.Id, ct));
    }

    [Fact]
    public async Task DeleteTrip_ShouldDeleteOnlyTargetTripAndReturnTrue_WhenTripExistsForUser()
    {
        var ct = TestContext.Current.CancellationToken;
        var user1 = TestData.NewUser();
        var user2 = TestData.NewUser();
        var movie = TestData.NewMovie("Test Movie");
        var tripToDelete = TestData.NewTrip(user1.Id, movie.Id, DateTime.UtcNow);
        var otherUser1Trip = TestData.NewTrip(user1.Id, movie.Id, DateTime.UtcNow.AddDays(-1));
        var user2Trip = TestData.NewTrip(user2.Id, movie.Id, DateTime.UtcNow);
        await fixture.Seed(
            users: [user1, user2],
            movies: [movie],
            trips: [tripToDelete, otherUser1Trip, user2Trip]);

        await using var db = fixture.CreateDbContext();
        var repository = new TripRepository(db);

        var result = await repository.DeleteTrip(userId: user1.Id, tripId: tripToDelete.Id, ct);

        Assert.True(result);
        await using var verifyDb = fixture.CreateDbContext();
        Assert.False(await verifyDb.Trips.AnyAsync(t => t.Id == tripToDelete.Id, ct));
        Assert.True(await verifyDb.Trips.AnyAsync(t => t.Id == otherUser1Trip.Id, ct));
        Assert.True(await verifyDb.Trips.AnyAsync(t => t.Id == user2Trip.Id, ct));
    }

    [Fact]
    public async Task DeleteTrip_ShouldThrowOperationCanceled_WhenCancellationTokenIsCancelled()
    {
        var ct = new CancellationToken(canceled: true);
        await using var db = fixture.CreateDbContext();
        var repository = new TripRepository(db);

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => repository.DeleteTrip(userId: Guid.NewGuid(), tripId: Guid.NewGuid(), ct));
    }
}
