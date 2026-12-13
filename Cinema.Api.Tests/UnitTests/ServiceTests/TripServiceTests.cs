using Cinema.Api.DTOs;
using Cinema.Api.Helpers;
using Cinema.Api.Models;
using Cinema.Api.Repositories;
using Cinema.Api.Services;
using Cinema.Api.Settings;
using Microsoft.Extensions.Options;
using Moq;

namespace Cinema.Api.Tests.UnitTests.ServiceTests;

public sealed class TripServiceTests
{
    private const string PosterBaseUrl = "https://image.tmdb.org/t/p/w500";

    private readonly Mock<ITripRepository> _mockRepo = new();
    private readonly TripService _tripService;

    public TripServiceTests()
    {
        var options = Options.Create(new TmdbSettings { PosterBaseUrl = PosterBaseUrl });
        _tripService = new TripService(_mockRepo.Object, options);
    }

    [Fact]
    public async Task MyTrips_ShouldReturnTripsWithFullPosterUrl_WhenUserHasTrips()
    {
        using var cts = new CancellationTokenSource();
        var ct = cts.Token;
        var userId = Guid.NewGuid();
        var watchedAt = new DateTime(2026, 11, 1, 19, 30, 0, DateTimeKind.Utc);
        var first = TestData.NewTripSummary(
            title: "Dune: Part Two",
            posterPath: "/1E5baAaEse26fej7uHcjOgEE2t2.jpg",
            watchedAt: watchedAt,
            cinemaName: "Odeon Leicester Square",
            format: Format.Dolby,
            pricePaid: 18.50M,
            notes: "Front row, great sound");
        var second = TestData.NewTripSummary(
            title: "Oppenheimer",
            posterPath: "/8Gxv8gSFCU0XGDykEGv7zR1n2ua.jpg",
            watchedAt: watchedAt.AddDays(-14),
            cinemaName: "BFI IMAX",
            format: Format.Imax,
            pricePaid: 22.00M);
        _mockRepo.Setup(m => m.MyTrips(userId, 3, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync([first, second]);
        List<TripSummaryResponse> expected =
        [
            new(first.Id, first.MovieId, first.Title, $"{PosterBaseUrl}{first.PosterPath}",
                first.WatchedAt, first.CinemaName, first.Format, first.PricePaid, first.Notes),
            new(second.Id, second.MovieId, second.Title, $"{PosterBaseUrl}{second.PosterPath}",
                second.WatchedAt, second.CinemaName, second.Format, second.PricePaid, second.Notes)
        ];

        var result = await _tripService.MyTrips(userId, 2, null, ct);

        Assert.Equal(expected, result.Items);
        _mockRepo.Verify(m => m.MyTrips(userId, 3, null, ct), Times.Once);
    }

    [Fact]
    public async Task MyTrips_ShouldReturnNullPosterUrl_WhenPosterPathIsNull()
    {
        using var cts = new CancellationTokenSource();
        var ct = cts.Token;
        var userId = Guid.NewGuid();
        var trip = TestData.NewTripSummary(posterPath: null);
        _mockRepo.Setup(m => m.MyTrips(userId, 2, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync([trip]);

        var result = await _tripService.MyTrips(userId, 1, null, ct);

        var single = Assert.Single(result.Items);
        Assert.Null(single.PosterUrl);
        _mockRepo.Verify(m => m.MyTrips(userId, 2, null, ct), Times.Once);
    }

    [Fact]
    public async Task MyTrips_ShouldReturnEmpty_WhenUserHasNoTrips()
    {
        using var cts = new CancellationTokenSource();
        var ct = cts.Token;
        var userId = Guid.NewGuid();
        _mockRepo.Setup(m => m.MyTrips(userId, 2, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var result = await _tripService.MyTrips(userId, 1, null, ct);

        Assert.Empty(result.Items);
        Assert.False(result.HasMore);
        Assert.Null(result.NextCursor);
        _mockRepo.Verify(m => m.MyTrips(userId, 2, null, ct), Times.Once);
    }

    [Fact]
    public async Task MyTrips_ShouldReturnHasMoreAndNextCursor_WhenMoreTripsExist()
    {
        using var cts = new CancellationTokenSource();
        var ct = cts.Token;
        var userId = Guid.NewGuid();
        var limit = 5;
        List<TripSummary> expected = [];
        for (var i = 1; i <= limit + 1; i++)
        {
            expected.Add(TestData.NewTripSummary(posterPath: null));
        }

        _mockRepo.Setup(m => m.MyTrips(userId, limit + 1, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var result = await _tripService.MyTrips(userId, limit, null, ct);

        var lastReturned = expected[limit - 1];
        var expectedCursor = new TripCursor(lastReturned.WatchedAt, lastReturned.CreatedAt, lastReturned.Id);
        Assert.Equal(
            expected.Take(limit).Select(t => t.Id),
            result.Items.Select(t => t.Id));
        Assert.True(result.HasMore);
        Assert.True(CursorCodec.TryDecodeTrip(result.NextCursor, out var decodedCursor));
        Assert.Equal(expectedCursor, decodedCursor);
        _mockRepo.Verify(m => m.MyTrips(userId, limit + 1, null, ct), Times.Once);
    }

    [Fact]
    public async Task MyTrips_ShouldReturnHasMoreFalseAndNullCursor_WhenNoMoreTripsExist()
    {
        using var cts = new CancellationTokenSource();
        var ct = cts.Token;
        var userId = Guid.NewGuid();
        var limit = 5;
        List<TripSummary> expected = [];
        for (var i = 0; i < limit; i++)
        {
            expected.Add(TestData.NewTripSummary(posterPath: null));
        }

        _mockRepo.Setup(m => m.MyTrips(userId, limit + 1, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var result = await _tripService.MyTrips(userId, limit, null, ct);

        Assert.Equal(expected.Select(t => t.Id), result.Items.Select(t => t.Id));
        Assert.False(result.HasMore);
        Assert.Null(result.NextCursor);
        _mockRepo.Verify(m => m.MyTrips(userId, limit + 1, null, ct), Times.Once);
    }

    [Fact]
    public async Task MyTrips_ShouldPassDecodedCursorToRepository_WhenCursorIsValid()
    {
        using var cts = new CancellationTokenSource();
        var ct = cts.Token;
        var watchedAt = DateTime.UtcNow.AddDays(-1);
        var createdAt = DateTime.UtcNow;
        var tripId = Guid.NewGuid();
        var expected = new TripCursor(watchedAt, createdAt, tripId);
        var userId = Guid.NewGuid();
        var trip = TestData.NewTripSummary(posterPath: null);
        _mockRepo.Setup(m => m.MyTrips(userId, 2, expected, It.IsAny<CancellationToken>()))
            .ReturnsAsync([trip]);

        var result = await _tripService.MyTrips(userId, 1, CursorCodec.EncodeTrip(expected), ct);

        var single = Assert.Single(result.Items);
        Assert.Equal(trip.Id, single.Id);
        _mockRepo.Verify(m => m.MyTrips(userId, 2, expected, ct), Times.Once);
    }

    [Fact]
    public async Task GetTrip_ShouldReturnNull_WhenRepoReturnsNull()
    {
        using var cts = new CancellationTokenSource();
        var ct = cts.Token;
        var userId = Guid.NewGuid();
        var tripId = Guid.NewGuid();
        _mockRepo.Setup(m => m.GetTrip(userId, tripId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((TripSummary?)null);

        var result = await _tripService.GetTrip(userId: userId, tripId: tripId, ct);

        Assert.Null(result);
        _mockRepo.Verify(m => m.GetTrip(userId, tripId, ct), Times.Once);
    }

    [Fact]
    public async Task GetTrip_ShouldReturnTripWithFullPosterUrl_WhenRepoReturnsSummary()
    {
        using var cts = new CancellationTokenSource();
        var ct = cts.Token;
        var userId = Guid.NewGuid();
        var movieId = Guid.NewGuid();
        var tripId = Guid.NewGuid();
        var watchedAt = new DateTime(2026, 11, 1, 19, 30, 0, DateTimeKind.Utc);
        var summary = TestData.NewTripSummary(
            title: "Dune: Part Two",
            posterPath: "/1E5baAaEse26fej7uHcjOgEE2t2.jpg",
            watchedAt: watchedAt,
            cinemaName: "Odeon Leicester Square",
            format: Format.Dolby,
            pricePaid: 18.50M,
            notes: "Front row, great sound",
            id: tripId,
            movieId: movieId);
        _mockRepo.Setup(m => m.GetTrip(userId, tripId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(summary);
        var expected = new TripSummaryResponse(
            summary.Id,
            summary.MovieId,
            summary.Title,
            $"{PosterBaseUrl}{summary.PosterPath}",
            summary.WatchedAt,
            summary.CinemaName,
            summary.Format,
            summary.PricePaid,
            summary.Notes);

        var result = await _tripService.GetTrip(userId: userId, tripId: tripId, ct);

        Assert.Equal(expected, result);
        _mockRepo.Verify(m => m.GetTrip(userId, tripId, ct), Times.Once);
    }

    [Fact]
    public async Task UpdateTrip_ShouldReturnNull_WhenRepoReturnsNull()
    {
        using var cts = new CancellationTokenSource();
        var ct = cts.Token;
        var userId = Guid.NewGuid();
        var tripId = Guid.NewGuid();
        var watchedAt = new DateTime(2026, 11, 1, 19, 30, 0, DateTimeKind.Utc);
        var request = new UpdateTripRequest(
            Guid.NewGuid(),
            "BFI IMAX",
            Format.Imax,
            watchedAt);
        _mockRepo.Setup(m => m.UpdateTrip(It.IsAny<Trip>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((TripSummary?)null);

        var result = await _tripService.UpdateTrip(userId: userId, tripId: tripId, request, ct);

        Assert.Null(result);
        _mockRepo.Verify(m => m.UpdateTrip(
            It.Is<Trip>(t =>
                t.Id == tripId &&
                t.UserId == userId &&
                t.MovieId == request.MovieId &&
                t.CinemaName == request.CinemaName &&
                t.Format == request.Format &&
                t.WatchedAt == watchedAt &&
                t.PricePaid == null &&
                t.Notes == null),
            ct), Times.Once);
    }

    [Fact]
    public async Task UpdateTrip_ShouldReturnTripWithFullPosterUrl_WhenRepoReturnsSummary()
    {
        using var cts = new CancellationTokenSource();
        var ct = cts.Token;
        var userId = Guid.NewGuid();
        var tripId = Guid.NewGuid();
        var movieId = Guid.NewGuid();
        var watchedAt = new DateTime(2026, 11, 1, 19, 30, 0, DateTimeKind.Utc);
        var request = new UpdateTripRequest(
            movieId,
            "Odeon Leicester Square",
            Format.Dolby,
            watchedAt,
            18.50M,
            "Front row, great sound");
        var summary = TestData.NewTripSummary(
            title: "Dune: Part Two",
            posterPath: "/1E5baAaEse26fej7uHcjOgEE2t2.jpg",
            watchedAt: watchedAt,
            cinemaName: request.CinemaName,
            format: request.Format,
            pricePaid: request.PricePaid,
            notes: request.Notes,
            id: tripId,
            movieId: movieId);
        _mockRepo.Setup(m => m.UpdateTrip(It.IsAny<Trip>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(summary);
        var expected = new TripSummaryResponse(
            summary.Id,
            summary.MovieId,
            summary.Title,
            $"{PosterBaseUrl}{summary.PosterPath}",
            summary.WatchedAt,
            summary.CinemaName,
            summary.Format,
            summary.PricePaid,
            summary.Notes);

        var result = await _tripService.UpdateTrip(userId: userId, tripId: tripId, request, ct);

        Assert.Equal(expected, result);
        _mockRepo.Verify(m => m.UpdateTrip(
            It.Is<Trip>(t =>
                t.Id == tripId &&
                t.UserId == userId &&
                t.MovieId == request.MovieId &&
                t.CinemaName == request.CinemaName &&
                t.Format == request.Format &&
                t.WatchedAt == watchedAt &&
                t.PricePaid == request.PricePaid &&
                t.Notes == request.Notes),
            ct), Times.Once);
    }

    [Fact]
    public async Task CreateTrip_ShouldReturnTripWithFullPosterUrl_WhenRepoReturnsSummary()
    {
        using var cts = new CancellationTokenSource();
        var ct = cts.Token;
        var userId = Guid.NewGuid();
        var movieId = Guid.NewGuid();
        var watchedAt = new DateTime(2026, 11, 1, 19, 30, 0, DateTimeKind.Utc);
        var request = new CreateTripRequest(
            movieId,
            "Odeon Leicester Square",
            Format.Dolby,
            watchedAt,
            18.50M,
            "Front row, great sound");
        var summary = TestData.NewTripSummary(
            title: "Dune: Part Two",
            posterPath: "/1E5baAaEse26fej7uHcjOgEE2t2.jpg",
            watchedAt: watchedAt,
            cinemaName: request.CinemaName,
            format: request.Format,
            pricePaid: request.PricePaid,
            notes: request.Notes,
            movieId: movieId);
        _mockRepo.Setup(m => m.CreateTrip(It.IsAny<Trip>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(summary);
        var expected = new TripSummaryResponse(
            summary.Id,
            summary.MovieId,
            summary.Title,
            $"{PosterBaseUrl}{summary.PosterPath}",
            summary.WatchedAt,
            summary.CinemaName,
            summary.Format,
            summary.PricePaid,
            summary.Notes);

        var before = DateTime.UtcNow;
        var result = await _tripService.CreateTrip(userId, request, ct);
        var after = DateTime.UtcNow;

        Assert.Equal(expected, result);
        _mockRepo.Verify(m => m.CreateTrip(
            It.Is<Trip>(t =>
                t.Id != Guid.Empty &&
                t.UserId == userId &&
                t.MovieId == request.MovieId &&
                t.CinemaName == request.CinemaName &&
                t.Format == request.Format &&
                t.WatchedAt == watchedAt &&
                t.PricePaid == request.PricePaid &&
                t.Notes == request.Notes &&
                t.CreatedAt >= before &&
                t.CreatedAt <= after &&
                t.CreatedAt.Kind == DateTimeKind.Utc),
            ct), Times.Once);
    }

    [Fact]
    public async Task CreateTrip_ShouldReturnNull_WhenRepoReturnsNull()
    {
        using var cts = new CancellationTokenSource();
        var ct = cts.Token;
        var userId = Guid.NewGuid();
        var request = new CreateTripRequest(
            Guid.NewGuid(),
            "BFI IMAX",
            Format.Imax);
        _mockRepo.Setup(m => m.CreateTrip(It.IsAny<Trip>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((TripSummary?)null);

        var before = DateTime.UtcNow;
        var result = await _tripService.CreateTrip(userId, request, ct);
        var after = DateTime.UtcNow;

        Assert.Null(result);
        _mockRepo.Verify(m => m.CreateTrip(
            It.Is<Trip>(t =>
                t.Id != Guid.Empty &&
                t.UserId == userId &&
                t.MovieId == request.MovieId &&
                t.CinemaName == request.CinemaName &&
                t.Format == request.Format &&
                t.WatchedAt >= before &&
                t.WatchedAt <= after &&
                t.WatchedAt.Kind == DateTimeKind.Utc &&
                t.PricePaid == null &&
                t.Notes == null &&
                t.CreatedAt >= before &&
                t.CreatedAt <= after &&
                t.CreatedAt.Kind == DateTimeKind.Utc),
            ct), Times.Once);
    }

    [Fact]
    public async Task DeleteTrip_ShouldReturnFalse_WhenRepoReturnsFalse()
    {
        using var cts = new CancellationTokenSource();
        var ct = cts.Token;
        var userId = Guid.NewGuid();
        var tripId = Guid.NewGuid();
        _mockRepo.Setup(m => m.DeleteTrip(userId, tripId, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await _tripService.DeleteTrip(userId: userId, tripId: tripId, ct);

        Assert.False(result);
        _mockRepo.Verify(m => m.DeleteTrip(userId, tripId, ct), Times.Once);
    }

    [Fact]
    public async Task DeleteTrip_ShouldReturnTrue_WhenRepoReturnsTrue()
    {
        using var cts = new CancellationTokenSource();
        var ct = cts.Token;
        var userId = Guid.NewGuid();
        var tripId = Guid.NewGuid();
        _mockRepo.Setup(m => m.DeleteTrip(userId, tripId, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var result = await _tripService.DeleteTrip(userId: userId, tripId: tripId, ct);

        Assert.True(result);
        _mockRepo.Verify(m => m.DeleteTrip(userId, tripId, ct), Times.Once);
    }
}
