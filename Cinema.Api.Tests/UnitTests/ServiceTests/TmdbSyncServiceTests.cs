using Cinema.Api.DTOs;
using Cinema.Api.Models;
using Cinema.Api.Repositories;
using Cinema.Api.Services;
using Cinema.Api.Settings;
using Cinema.Api.Tests.Fakes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;

namespace Cinema.Api.Tests.UnitTests.ServiceTests;

public sealed class TmdbSyncServiceTests
{
    private static readonly DateTimeOffset FixedUtcNow = new(2026, 12, 24, 14, 0, 0, TimeSpan.Zero);

    public static TheoryData<string> FailureScenarios =>
    [
        nameof(TmdbStatus.Unauthorized),
        nameof(TmdbStatus.NotFound),
        nameof(HttpRequestException)
    ];

    [Fact]
    public async Task SyncNowPlaying_ShouldSyncAllFetchedMovies_WhenAllPagedRequestsSucceed()
    {
        var ct = TestContext.Current.CancellationToken;
        var (service, mockTmdb, mockRepo, _, logger) = CreateService();
        var page1Movie1 = TestData.NewTmdbMovieResponse(
            title: "Fight Club",
            overview: "An insomniac office worker.",
            posterPath: "/fightclub.jpg",
            releaseDate: "1999-11-12",
            voteAverage: 8.4M,
            voteCount: 29000);
        var page1Movie2 = TestData.NewTmdbMovieResponse(
            title: "Dune: Part Two",
            overview: null,
            posterPath: null,
            releaseDate: null,
            voteAverage: null,
            voteCount: null);
        var page2Movie = TestData.NewTmdbMovieResponse(
            title: "Interstellar",
            overview: "A team of explorers travel through a wormhole.",
            posterPath: "/interstellar.jpg",
            releaseDate: "2014-11-07",
            voteAverage: 8.5M,
            voteCount: 35000);
        mockTmdb.Setup(c => c.GetNowPlaying(1, ct))
            .ReturnsAsync(TmdbResult<TmdbMovieListResponse>.Ok(
                new TmdbMovieListResponse(1, 2, [page1Movie1, page1Movie2])));
        mockTmdb.Setup(c => c.GetNowPlaying(2, ct))
            .ReturnsAsync(TmdbResult<TmdbMovieListResponse>.Ok(
                new TmdbMovieListResponse(2, 2, [page2Movie])));
        IReadOnlyList<Movie>? upserted = null;
        IReadOnlySet<int>? syncedIds = null;
        mockRepo.Setup(r => r.UpsertSummary(It.IsAny<IReadOnlyList<Movie>>(), ct))
            .Callback<IReadOnlyList<Movie>, CancellationToken>((movies, _) => upserted = movies)
            .ReturnsAsync(3);
        mockRepo.Setup(r => r.SyncNowPlaying(It.IsAny<IReadOnlySet<int>>(), ct))
            .Callback<IReadOnlySet<int>, CancellationToken>((ids, _) => syncedIds = ids)
            .ReturnsAsync(3);

        await service.SyncNowPlaying(ct);

        mockRepo.Verify(r => r.UpsertSummary(It.IsAny<IReadOnlyList<Movie>>(), ct), Times.Once);
        mockRepo.Verify(r => r.SyncNowPlaying(It.IsAny<IReadOnlySet<int>>(), ct), Times.Once);
        Assert.Collection(upserted!,
            m => AssertMappedMovie(page1Movie1, m, new DateOnly(1999, 11, 12)),
            m => AssertMappedMovie(page1Movie2, m, null),
            m => AssertMappedMovie(page2Movie, m, new DateOnly(2014, 11, 7)));
        Assert.Equal([page1Movie1.Id, page1Movie2.Id, page2Movie.Id], syncedIds!.Order());
        Assert.DoesNotContain(logger.Entries, e => e.Level >= LogLevel.Warning);
    }

    [Fact]
    public async Task SyncNowPlaying_ShouldCapAtMaxPages_WhenTotalPagesGreaterThanMaxPages()
    {
        var ct = TestContext.Current.CancellationToken;
        var settings = CreateSettings(maxPages: 2);
        var (service, mockTmdb, mockRepo, _, logger) = CreateService(settings);
        var movie1 = TestData.NewTmdbMovieResponse("Movie 1");
        var movie2 = TestData.NewTmdbMovieResponse("Movie 2");
        mockTmdb.Setup(c => c.GetNowPlaying(1, ct))
            .ReturnsAsync(TmdbResult<TmdbMovieListResponse>.Ok(new TmdbMovieListResponse(1, 5, [movie1])));
        mockTmdb.Setup(c => c.GetNowPlaying(2, ct))
            .ReturnsAsync(TmdbResult<TmdbMovieListResponse>.Ok(new TmdbMovieListResponse(2, 5, [movie2])));
        IReadOnlyList<Movie>? upserted = null;
        IReadOnlySet<int>? syncedIds = null;
        mockRepo.Setup(r => r.UpsertSummary(It.IsAny<IReadOnlyList<Movie>>(), ct))
            .Callback<IReadOnlyList<Movie>, CancellationToken>((movies, _) => upserted = movies)
            .ReturnsAsync(2);
        mockRepo.Setup(r => r.SyncNowPlaying(It.IsAny<IReadOnlySet<int>>(), ct))
            .Callback<IReadOnlySet<int>, CancellationToken>((ids, _) => syncedIds = ids)
            .ReturnsAsync(2);

        await service.SyncNowPlaying(ct);

        mockTmdb.Verify(c => c.GetNowPlaying(3, It.IsAny<CancellationToken>()), Times.Never);
        Assert.Equal([movie1.Id, movie2.Id], upserted!.Select(m => m.TmdbId));
        Assert.Equal([movie1.Id, movie2.Id], syncedIds!.Order());
        Assert.Contains(logger.Entries, e => e.Level == LogLevel.Warning);
    }

    [Fact]
    public async Task SyncNowPlaying_ShouldNotUpsertOrSyncNowPlaying_WhenTmdbReturnsEmptyResults()
    {
        var ct = TestContext.Current.CancellationToken;
        var (service, mockTmdb, mockRepo, _, _) = CreateService();
        mockTmdb.Setup(c => c.GetNowPlaying(1, ct))
            .ReturnsAsync(TmdbResult<TmdbMovieListResponse>.Ok(new TmdbMovieListResponse(1, 1, [])));

        await service.SyncNowPlaying(ct);

        mockRepo.Verify(
            r => r.UpsertSummary(It.IsAny<IReadOnlyList<Movie>>(), It.IsAny<CancellationToken>()),
            Times.Never);
        mockRepo.Verify(
            r => r.SyncNowPlaying(It.IsAny<IReadOnlySet<int>>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task SyncNowPlaying_ShouldNormaliseOptionalFieldsToNull_WhenOptionalFieldsAreBlankOrWhitespace(
        string? value)
    {
        var ct = TestContext.Current.CancellationToken;
        var (service, mockTmdb, mockRepo, _, _) = CreateService();
        var tmdbMovie = TestData.NewTmdbMovieResponse(overview: value, posterPath: value);
        mockTmdb.Setup(c => c.GetNowPlaying(1, ct))
            .ReturnsAsync(TmdbResult<TmdbMovieListResponse>.Ok(new TmdbMovieListResponse(1, 1, [tmdbMovie])));
        IReadOnlyList<Movie>? upserted = null;
        mockRepo.Setup(r => r.UpsertSummary(It.IsAny<IReadOnlyList<Movie>>(), ct))
            .Callback<IReadOnlyList<Movie>, CancellationToken>((movies, _) => upserted = movies)
            .ReturnsAsync(1);
        mockRepo.Setup(r => r.SyncNowPlaying(It.IsAny<IReadOnlySet<int>>(), ct))
            .ReturnsAsync(1);

        await service.SyncNowPlaying(ct);

        var movie = Assert.Single(upserted!);
        Assert.Null(movie.Overview);
        Assert.Null(movie.PosterPath);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-a-date")]
    [InlineData("2026-13-45")]
    [InlineData("12/11/1999")]
    public async Task SyncNowPlaying_ShouldMapReleaseDateToNull_WhenReleaseDateIsMissingOrInvalid(
        string? releaseDate)
    {
        var ct = TestContext.Current.CancellationToken;
        var (service, mockTmdb, mockRepo, _, _) = CreateService();
        var tmdbMovie = TestData.NewTmdbMovieResponse(releaseDate: releaseDate);
        mockTmdb.Setup(c => c.GetNowPlaying(1, ct))
            .ReturnsAsync(TmdbResult<TmdbMovieListResponse>.Ok(new TmdbMovieListResponse(1, 1, [tmdbMovie])));
        IReadOnlyList<Movie>? upserted = null;
        mockRepo.Setup(r => r.UpsertSummary(It.IsAny<IReadOnlyList<Movie>>(), ct))
            .Callback<IReadOnlyList<Movie>, CancellationToken>((movies, _) => upserted = movies)
            .ReturnsAsync(1);
        mockRepo.Setup(r => r.SyncNowPlaying(It.IsAny<IReadOnlySet<int>>(), ct))
            .ReturnsAsync(1);

        await service.SyncNowPlaying(ct);

        var movie = Assert.Single(upserted!);
        Assert.Null(movie.ReleaseDateUk);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task SyncNowPlaying_ShouldSkipMovies_WhenTitleIsBlankOrWhitespace(string blankTitle)
    {
        var ct = TestContext.Current.CancellationToken;
        var (service, mockTmdb, mockRepo, _, logger) = CreateService();
        var invalidMovie = TestData.NewTmdbMovieResponse(title: blankTitle);
        var validMovie = TestData.NewTmdbMovieResponse("Valid Movie");
        mockTmdb.Setup(c => c.GetNowPlaying(1, ct))
            .ReturnsAsync(TmdbResult<TmdbMovieListResponse>.Ok(
                new TmdbMovieListResponse(1, 1, [invalidMovie, validMovie])));
        IReadOnlyList<Movie>? upserted = null;
        IReadOnlySet<int>? syncedIds = null;
        mockRepo.Setup(r => r.UpsertSummary(It.IsAny<IReadOnlyList<Movie>>(), ct))
            .Callback<IReadOnlyList<Movie>, CancellationToken>((movies, _) => upserted = movies)
            .ReturnsAsync(1);
        mockRepo.Setup(r => r.SyncNowPlaying(It.IsAny<IReadOnlySet<int>>(), ct))
            .Callback<IReadOnlySet<int>, CancellationToken>((ids, _) => syncedIds = ids)
            .ReturnsAsync(1);

        await service.SyncNowPlaying(ct);

        Assert.Equal(validMovie.Id, Assert.Single(upserted!).TmdbId);
        Assert.Equal([validMovie.Id], syncedIds!);
        Assert.Contains(logger.Entries, e => e.Level == LogLevel.Warning);
    }

    [Fact]
    public async Task SyncNowPlaying_ShouldRetrySamePageAfterDelay_WhenTmdbReturns429WithRetryAfter()
    {
        var ct = TestContext.Current.CancellationToken;
        var retryAfter = TimeSpan.FromSeconds(7);
        var (service, mockTmdb, mockRepo, timeProvider, _) = CreateService();
        mockTmdb.SetupSequence(c => c.GetNowPlaying(1, ct))
            .ReturnsAsync(TmdbResult<TmdbMovieListResponse>.Fail(TmdbStatus.RateLimited, retryAfter))
            .ReturnsAsync(TmdbResult<TmdbMovieListResponse>.Ok(
                new TmdbMovieListResponse(1, 1, [TestData.NewTmdbMovieResponse()])));
        mockRepo.Setup(r => r.UpsertSummary(It.IsAny<IReadOnlyList<Movie>>(), ct)).ReturnsAsync(1);
        mockRepo.Setup(r => r.SyncNowPlaying(It.IsAny<IReadOnlySet<int>>(), ct)).ReturnsAsync(1);

        await service.SyncNowPlaying(ct);

        Assert.Equal([retryAfter], timeProvider.Delays);
        mockRepo.Verify(r => r.UpsertSummary(It.IsAny<IReadOnlyList<Movie>>(), ct), Times.Once);
        mockRepo.Verify(r => r.SyncNowPlaying(It.IsAny<IReadOnlySet<int>>(), ct), Times.Once);
    }

    [Fact]
    public async Task SyncNowPlaying_ShouldUseDefaultRetryAfter_WhenRetryAfterIsNullAndTmdbReturns429()
    {
        var ct = TestContext.Current.CancellationToken;
        var defaultRetryAfter = TimeSpan.FromSeconds(5);
        var settings = CreateSettings(defaultRetryAfter: defaultRetryAfter);
        var (service, mockTmdb, mockRepo, timeProvider, _) = CreateService(settings);
        mockTmdb.SetupSequence(c => c.GetNowPlaying(1, ct))
            .ReturnsAsync(TmdbResult<TmdbMovieListResponse>.Fail(TmdbStatus.RateLimited))
            .ReturnsAsync(TmdbResult<TmdbMovieListResponse>.Ok(
                new TmdbMovieListResponse(1, 1, [TestData.NewTmdbMovieResponse()])));
        mockRepo.Setup(r => r.UpsertSummary(It.IsAny<IReadOnlyList<Movie>>(), ct)).ReturnsAsync(1);
        mockRepo.Setup(r => r.SyncNowPlaying(It.IsAny<IReadOnlySet<int>>(), ct)).ReturnsAsync(1);

        await service.SyncNowPlaying(ct);

        Assert.Equal([defaultRetryAfter], timeProvider.Delays);
        mockRepo.Verify(r => r.SyncNowPlaying(It.IsAny<IReadOnlySet<int>>(), ct), Times.Once);
    }

    [Fact]
    public async Task SyncNowPlaying_ShouldCapRetryDelayAtMaxRetryAfter_WhenRetryAfterExceedsMax()
    {
        var ct = TestContext.Current.CancellationToken;
        var maxRetryAfter = TimeSpan.FromSeconds(30);
        var settings = CreateSettings(maxRetryAfter: maxRetryAfter);
        var (service, mockTmdb, mockRepo, timeProvider, _) = CreateService(settings);
        mockTmdb.SetupSequence(c => c.GetNowPlaying(1, ct))
            .ReturnsAsync(TmdbResult<TmdbMovieListResponse>.Fail(
                TmdbStatus.RateLimited,
                TimeSpan.FromMinutes(5)))
            .ReturnsAsync(TmdbResult<TmdbMovieListResponse>.Ok(
                new TmdbMovieListResponse(1, 1, [TestData.NewTmdbMovieResponse()])));
        mockRepo.Setup(r => r.UpsertSummary(It.IsAny<IReadOnlyList<Movie>>(), ct)).ReturnsAsync(1);
        mockRepo.Setup(r => r.SyncNowPlaying(It.IsAny<IReadOnlySet<int>>(), ct)).ReturnsAsync(1);

        await service.SyncNowPlaying(ct);

        Assert.Equal([maxRetryAfter], timeProvider.Delays);
        mockRepo.Verify(r => r.SyncNowPlaying(It.IsAny<IReadOnlySet<int>>(), ct), Times.Once);
    }

    [Fact]
    public async Task SyncNowPlaying_ShouldUpsertPreviousPagesAndSkipSyncNowPlaying_WhenMaxRateLimitRetriesExhausted()
    {
        var ct = TestContext.Current.CancellationToken;
        var retryAfter = TimeSpan.FromSeconds(3);
        var settings = CreateSettings(maxRateLimitRetries: 2);
        var (service, mockTmdb, mockRepo, timeProvider, logger) = CreateService(settings);
        var page1Movie = TestData.NewTmdbMovieResponse("Page 1 Movie");
        mockTmdb.Setup(c => c.GetNowPlaying(1, ct))
            .ReturnsAsync(TmdbResult<TmdbMovieListResponse>.Ok(new TmdbMovieListResponse(1, 2, [page1Movie])));
        mockTmdb.Setup(c => c.GetNowPlaying(2, ct))
            .ReturnsAsync(TmdbResult<TmdbMovieListResponse>.Fail(TmdbStatus.RateLimited, retryAfter));
        IReadOnlyList<Movie>? upserted = null;
        mockRepo.Setup(r => r.UpsertSummary(It.IsAny<IReadOnlyList<Movie>>(), ct))
            .Callback<IReadOnlyList<Movie>, CancellationToken>((movies, _) => upserted = movies)
            .ReturnsAsync(1);

        await service.SyncNowPlaying(ct);

        mockTmdb.Verify(c => c.GetNowPlaying(2, ct), Times.Exactly(3));
        Assert.Equal([retryAfter, retryAfter], timeProvider.Delays);
        Assert.Equal(page1Movie.Id, Assert.Single(upserted!).TmdbId);
        mockRepo.Verify(
            r => r.SyncNowPlaying(It.IsAny<IReadOnlySet<int>>(), It.IsAny<CancellationToken>()),
            Times.Never);
        Assert.Contains(logger.Entries, e => e.Level is LogLevel.Warning or LogLevel.Error);
    }

    [Theory]
    [MemberData(nameof(FailureScenarios))]
    public async Task SyncNowPlaying_ShouldStop_WhenFailureIsReturnedFromTmdbOnPage1(string failureScenario)
    {
        var ct = TestContext.Current.CancellationToken;
        var (service, mockTmdb, mockRepo, _, logger) = CreateService();
        SetupFailure(mockTmdb, page: 1, failureScenario, ct);

        await service.SyncNowPlaying(ct);

        mockTmdb.Verify(c => c.GetNowPlaying(2, It.IsAny<CancellationToken>()), Times.Never);
        mockRepo.Verify(
            r => r.UpsertSummary(It.IsAny<IReadOnlyList<Movie>>(), It.IsAny<CancellationToken>()),
            Times.Never);
        mockRepo.Verify(
            r => r.SyncNowPlaying(It.IsAny<IReadOnlySet<int>>(), It.IsAny<CancellationToken>()),
            Times.Never);
        Assert.Contains(logger.Entries, e => e.Level is LogLevel.Warning or LogLevel.Error);
    }

    [Theory]
    [MemberData(nameof(FailureScenarios))]
    public async Task SyncNowPlaying_ShouldUpsertPreviousPagesAndSkipSyncNowPlaying_WhenFailureOccursAfterPage1(
        string failureScenario)
    {
        var ct = TestContext.Current.CancellationToken;
        var (service, mockTmdb, mockRepo, _, logger) = CreateService();
        var page1Movie = TestData.NewTmdbMovieResponse("Page 1 Movie");
        mockTmdb.Setup(c => c.GetNowPlaying(1, ct))
            .ReturnsAsync(TmdbResult<TmdbMovieListResponse>.Ok(new TmdbMovieListResponse(1, 3, [page1Movie])));
        SetupFailure(mockTmdb, page: 2, failureScenario, ct);
        IReadOnlyList<Movie>? upserted = null;
        mockRepo.Setup(r => r.UpsertSummary(It.IsAny<IReadOnlyList<Movie>>(), ct))
            .Callback<IReadOnlyList<Movie>, CancellationToken>((movies, _) => upserted = movies)
            .ReturnsAsync(1);

        await service.SyncNowPlaying(ct);

        mockTmdb.Verify(c => c.GetNowPlaying(3, It.IsAny<CancellationToken>()), Times.Never);
        Assert.Equal(page1Movie.Id, Assert.Single(upserted!).TmdbId);
        mockRepo.Verify(
            r => r.SyncNowPlaying(It.IsAny<IReadOnlySet<int>>(), It.IsAny<CancellationToken>()),
            Times.Never);
        Assert.Contains(logger.Entries, e => e.Level is LogLevel.Warning or LogLevel.Error);
    }

    [Fact]
    public async Task SyncNowPlaying_ShouldThrowOperationCanceledException_WhenCancellationTokenIsCancelled()
    {
        var ct = new CancellationToken(canceled: true);
        var (service, mockTmdb, mockRepo, _, _) = CreateService();
        mockTmdb.Setup(c => c.GetNowPlaying(1, ct))
            .ThrowsAsync(new OperationCanceledException(ct));

        await Assert.ThrowsAsync<OperationCanceledException>(() => service.SyncNowPlaying(ct));

        mockRepo.Verify(
            r => r.UpsertSummary(It.IsAny<IReadOnlyList<Movie>>(), It.IsAny<CancellationToken>()),
            Times.Never);
        mockRepo.Verify(
            r => r.SyncNowPlaying(It.IsAny<IReadOnlySet<int>>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    private static void AssertMappedMovie(TmdbMovieResponse expected, Movie actual, DateOnly? expectedReleaseDate)
    {
        Assert.NotEqual(Guid.Empty, actual.Id);
        Assert.Equal(expected.Id, actual.TmdbId);
        Assert.Equal(expected.Title, actual.Title);
        Assert.Equal(expected.Overview, actual.Overview);
        Assert.Equal(expected.PosterPath, actual.PosterPath);
        Assert.Equal(expectedReleaseDate, actual.ReleaseDateUk);
        Assert.Equal(expected.VoteAverage, actual.TmdbVoteAverage);
        Assert.Equal(expected.VoteCount, actual.TmdbVoteCount);
        Assert.Equal(FixedUtcNow.UtcDateTime, actual.CreatedAt);
        Assert.Null(actual.RuntimeMinutes);
        Assert.Null(actual.LastSyncedAt);
        Assert.True(actual.IsNowPlayingUk);
    }

    private static (
        TmdbSyncService Service,
        Mock<ITmdbClient> TmdbClient,
        Mock<IMovieRepository> MovieRepo,
        RecordingTimeProvider TimeProvider,
        FakeLogger<TmdbSyncService> Logger) CreateService(TmdbSyncSettings? settings = null)
    {
        var mockTmdb = new Mock<ITmdbClient>();
        var mockRepo = new Mock<IMovieRepository>();
        var timeProvider = new RecordingTimeProvider(FixedUtcNow);
        var logger = new FakeLogger<TmdbSyncService>();
        var service = new TmdbSyncService(
            mockTmdb.Object,
            mockRepo.Object,
            Options.Create(settings ?? CreateSettings()),
            timeProvider,
            logger);

        return (service, mockTmdb, mockRepo, timeProvider, logger);
    }

    private static TmdbSyncSettings CreateSettings(
        int maxPages = 20,
        int maxRateLimitRetries = 3,
        TimeSpan? defaultRetryAfter = null,
        TimeSpan? maxRetryAfter = null) => new()
        {
            Enabled = true,
            StartupDelay = TimeSpan.FromMinutes(1),
            NowPlayingInterval = TimeSpan.FromHours(6),
            MaxPages = maxPages,
            MaxRateLimitRetries = maxRateLimitRetries,
            DefaultRetryAfter = defaultRetryAfter ?? TimeSpan.FromSeconds(5),
            MaxRetryAfter = maxRetryAfter ?? TimeSpan.FromMinutes(1)
        };

    private static void SetupFailure(
        Mock<ITmdbClient> mockTmdb,
        int page,
        string failureScenario,
        CancellationToken ct)
    {
        switch (failureScenario)
        {
            case nameof(TmdbStatus.Unauthorized):
                mockTmdb.Setup(c => c.GetNowPlaying(page, ct))
                    .ReturnsAsync(TmdbResult<TmdbMovieListResponse>.Fail(TmdbStatus.Unauthorized));
                break;
            case nameof(TmdbStatus.NotFound):
                mockTmdb.Setup(c => c.GetNowPlaying(page, ct))
                    .ReturnsAsync(TmdbResult<TmdbMovieListResponse>.Fail(TmdbStatus.NotFound));
                break;
            case nameof(HttpRequestException):
                mockTmdb.Setup(c => c.GetNowPlaying(page, ct))
                    .ThrowsAsync(new HttpRequestException("TMDB server error."));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(failureScenario), failureScenario, null);
        }
    }
}
