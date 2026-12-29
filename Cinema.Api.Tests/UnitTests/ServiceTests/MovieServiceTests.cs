using Cinema.Api.DTOs;
using Cinema.Api.Helpers;
using Cinema.Api.Repositories;
using Cinema.Api.Services;
using Cinema.Api.Settings;
using Microsoft.Extensions.Options;
using Moq;

namespace Cinema.Api.Tests.UnitTests.ServiceTests;

public sealed class MovieServiceTests
{
    private const string PosterBaseUrl = "https://image.tmdb.org/t/p/w500";

    private readonly Mock<IMovieRepository> _mockRepo = new();
    private readonly MovieService _movieService;

    public MovieServiceTests()
    {
        var options = Options.Create(new TmdbSettings { PosterBaseUrl = PosterBaseUrl });
        _movieService = new MovieService(_mockRepo.Object, options);
    }

    [Fact]
    public async Task GetMovies_ShouldReturnAllMoviesFromRepoWithBuiltPosterUrl_WhenRepoReturnsMultipleMovies()
    {
        using var cts = new CancellationTokenSource();
        var ct = cts.Token;
        var first = TestData.NewMovieSummary(
            title: "Dune: Part Two",
            posterPath: "/1E5baAaEse26fej7uHcjOgEE2t2.jpg",
            releaseDateUk: new DateOnly(2024, 3, 1),
            tmdbVoteAverage: 8.2M,
            tmdbVoteCount: 5400,
            isNowPlayingUk: true);
        var second = TestData.NewMovieSummary(
            title: "Untitled Sci-Fi",
            posterPath: null,
            releaseDateUk: null,
            tmdbVoteAverage: null,
            tmdbVoteCount: null,
            isNowPlayingUk: false);
        _mockRepo.Setup(m => m.GetMovies(3, null, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync([first, second]);
        List<MovieSummaryResponse> expected =
        [
            new(first.Id, first.Title, $"{PosterBaseUrl}{first.PosterPath}",
                first.ReleaseDateUk, first.TmdbVoteAverage, first.TmdbVoteCount, first.IsNowPlayingUk),
            new(second.Id, second.Title, null,
                second.ReleaseDateUk, second.TmdbVoteAverage, second.TmdbVoteCount, second.IsNowPlayingUk)
        ];

        var result = await _movieService.GetMovies(2, null, null, ct);

        Assert.Equal(expected, result.Items);
        Assert.False(result.HasMore);
        Assert.Null(result.NextCursor);
        _mockRepo.Verify(m => m.GetMovies(3, null, null, ct), Times.Once);
    }

    [Fact]
    public async Task GetMovies_ShouldReturnEmptyList_WhenRepoReturnsNoMovies()
    {
        using var cts = new CancellationTokenSource();
        var ct = cts.Token;
        _mockRepo.Setup(m => m.GetMovies(2, null, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var result = await _movieService.GetMovies(1, null, null, ct);

        Assert.Empty(result.Items);
        Assert.False(result.HasMore);
        Assert.Null(result.NextCursor);
        _mockRepo.Verify(m => m.GetMovies(2, null, null, ct), Times.Once);
    }

    [Fact]
    public async Task GetMovies_ShouldBuildCursor_WhenRepoReturnsMoreMoviesThanLimit()
    {
        using var cts = new CancellationTokenSource();
        var ct = cts.Token;
        var limit = 5;
        List<MovieSummary> expected = [];
        for (var i = 1; i <= limit + 1; i++)
        {
            expected.Add(TestData.NewMovieSummary(
                title: $"Movie {i}",
                posterPath: null,
                releaseDateUk: new DateOnly(2026, 1, i)));
        }

        _mockRepo.Setup(m => m.GetMovies(limit + 1, null, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var result = await _movieService.GetMovies(limit, null, null, ct);

        var lastReturned = expected[limit - 1];
        var expectedCursor = new MovieCursor(lastReturned.Title, lastReturned.ReleaseDateUk, lastReturned.Id);
        Assert.Equal(
            expected.Take(limit).Select(m => m.Id),
            result.Items.Select(m => m.Id));
        Assert.True(result.HasMore);
        Assert.True(CursorCodec.TryDecodeMovie(result.NextCursor, out var decodedCursor));
        Assert.Equal(expectedCursor, decodedCursor);
        _mockRepo.Verify(m => m.GetMovies(limit + 1, null, null, ct), Times.Once);
    }

    [Fact]
    public async Task GetMovies_ShouldThrowOperationCanceledException_WhenRepoThrowsOperationCanceledException()
    {
        using var cts = new CancellationTokenSource();
        var ct = cts.Token;
        _mockRepo.Setup(m => m.GetMovies(11, null, null, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException(ct));

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => _movieService.GetMovies(10, null, null, ct));

        _mockRepo.Verify(m => m.GetMovies(11, null, null, ct), Times.Once);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\n")]
    public async Task GetMovies_ShouldNormaliseSearchToNull_WhenSearchIsEmptyOrWhitespace(string search)
    {
        using var cts = new CancellationTokenSource();
        var ct = cts.Token;
        _mockRepo.Setup(m => m.GetMovies(2, null, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var result = await _movieService.GetMovies(1, null, search, ct);

        Assert.Empty(result.Items);
        _mockRepo.Verify(m => m.GetMovies(2, null, null, ct), Times.Once);
    }

    [Fact]
    public async Task GetMovies_ShouldTrimSearch_WhenSearchHasLeadingOrTrailingWhitespace()
    {
        using var cts = new CancellationTokenSource();
        var ct = cts.Token;
        var movie = TestData.NewMovieSummary(title: "Dune", posterPath: null);
        _mockRepo.Setup(m => m.GetMovies(2, null, "dune", It.IsAny<CancellationToken>()))
            .ReturnsAsync([movie]);

        var result = await _movieService.GetMovies(1, null, "  dune  ", ct);

        var single = Assert.Single(result.Items);
        Assert.Equal(movie.Id, single.Id);
        _mockRepo.Verify(m => m.GetMovies(2, null, "dune", ct), Times.Once);
    }

    [Fact]
    public async Task GetMovies_ShouldPassDecodedCursorToRepo_WhenCursorIsValid()
    {
        using var cts = new CancellationTokenSource();
        var ct = cts.Token;
        var expectedCursor = new MovieCursor(
            Title: "Dune",
            ReleaseDateUk: new DateOnly(2021, 10, 21),
            MovieId: Guid.NewGuid());
        var movie = TestData.NewMovieSummary(title: "E.T.", posterPath: null);
        _mockRepo.Setup(m => m.GetMovies(2, expectedCursor, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync([movie]);

        var result = await _movieService.GetMovies(1, CursorCodec.EncodeMovie(expectedCursor), null, ct);

        var single = Assert.Single(result.Items);
        Assert.Equal(movie.Id, single.Id);
        _mockRepo.Verify(m => m.GetMovies(2, expectedCursor, null, ct), Times.Once);
    }

    [Fact]
    public async Task GetMovies_ShouldReturnHasMoreAsFalseAndNullNextCursor_WhenRepoReturnsLimitItems()
    {
        using var cts = new CancellationTokenSource();
        var ct = cts.Token;
        var limit = 5;
        List<MovieSummary> expected = [];
        for (var i = 0; i < limit; i++)
        {
            expected.Add(TestData.NewMovieSummary(posterPath: null));
        }

        _mockRepo.Setup(m => m.GetMovies(limit + 1, null, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var result = await _movieService.GetMovies(limit, null, null, ct);

        Assert.Equal(expected.Select(m => m.Id), result.Items.Select(m => m.Id));
        Assert.False(result.HasMore);
        Assert.Null(result.NextCursor);
        _mockRepo.Verify(m => m.GetMovies(limit + 1, null, null, ct), Times.Once);
    }

    [Fact]
    public async Task GetMovie_ShouldReturnMovieWithFullPosterUrl_WhenRepoReturnsMovie()
    {
        using var cts = new CancellationTokenSource();
        var ct = cts.Token;
        var movie = TestData.NewMovieDetails(
            title: "Dune: Part Two",
            overview: "Paul Atreides unites with the Fremen.",
            posterPath: "/1E5baAaEse26fej7uHcjOgEE2t2.jpg",
            releaseDateUk: new DateOnly(2024, 3, 1),
            runtimeMinutes: 166,
            tmdbVoteAverage: 8.2M,
            tmdbVoteCount: 5400,
            isNowPlayingUk: true);
        _mockRepo.Setup(m => m.GetMovie(movie.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(movie);
        var expected = new MovieDetailsResponse(
            movie.Id,
            movie.Title,
            movie.Overview,
            $"{PosterBaseUrl}{movie.PosterPath}",
            movie.ReleaseDateUk,
            movie.RuntimeMinutes,
            movie.TmdbVoteAverage,
            movie.TmdbVoteCount,
            movie.IsNowPlayingUk);

        var result = await _movieService.GetMovie(movie.Id, ct);

        Assert.Equal(expected, result);
        _mockRepo.Verify(m => m.GetMovie(movie.Id, ct), Times.Once);
    }

    [Fact]
    public async Task GetMovie_ShouldReturnNullPosterUrl_WhenPosterPathIsNull()
    {
        using var cts = new CancellationTokenSource();
        var ct = cts.Token;
        var movie = TestData.NewMovieDetails(
            title: "Untitled Sci-Fi",
            overview: null,
            posterPath: null,
            releaseDateUk: null,
            runtimeMinutes: null,
            tmdbVoteAverage: null,
            tmdbVoteCount: null,
            isNowPlayingUk: false);
        _mockRepo.Setup(m => m.GetMovie(movie.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(movie);
        var expected = new MovieDetailsResponse(
            movie.Id,
            movie.Title,
            null,
            null,
            null,
            null,
            null,
            null,
            false);

        var result = await _movieService.GetMovie(movie.Id, ct);

        Assert.Equal(expected, result);
        _mockRepo.Verify(m => m.GetMovie(movie.Id, ct), Times.Once);
    }

    [Fact]
    public async Task GetMovie_ShouldReturnNull_WhenRepoReturnsNull()
    {
        using var cts = new CancellationTokenSource();
        var ct = cts.Token;
        var movieId = Guid.NewGuid();
        _mockRepo.Setup(m => m.GetMovie(movieId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((MovieDetails?)null);

        var result = await _movieService.GetMovie(movieId, ct);

        Assert.Null(result);
        _mockRepo.Verify(m => m.GetMovie(movieId, ct), Times.Once);
    }

    [Fact]
    public async Task GetMovie_ShouldThrowOperationCanceledException_WhenRepoThrowsOperationCanceledException()
    {
        using var cts = new CancellationTokenSource();
        var ct = cts.Token;
        var movieId = Guid.NewGuid();
        _mockRepo.Setup(m => m.GetMovie(movieId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException(ct));

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => _movieService.GetMovie(movieId, ct));

        _mockRepo.Verify(m => m.GetMovie(movieId, ct), Times.Once);
    }
}
