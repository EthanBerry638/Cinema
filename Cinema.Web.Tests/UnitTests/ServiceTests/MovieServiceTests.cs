using System.Net;
using System.Text;
using Cinema.Web.Services;
using Cinema.Web.Tests.Fakes;

namespace Cinema.Web.Tests.UnitTests.ServiceTests;

public sealed class MovieServiceTests
{
    private static readonly Uri TestBaseUri = new("https://test.local/");

    [Fact]
    public async Task GetMovies_ShouldReturnItemsWithCursor_WhenApiReturns200WithCursor()
    {
        var ct = TestContext.Current.CancellationToken;
        var movieId = Guid.NewGuid();
        var json = $$"""
            {
                "items": [{{MovieSummaryJson(movieId)}}],
                "hasMore": true,
                "nextCursor": "abc123"
            }
            """;
        var (service, handler) = CreateService((_, _) => JsonResponse(HttpStatusCode.OK, json));

        var result = await service.GetMovies(ct: ct);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Data);
        Assert.True(result.Data.HasMore);
        Assert.Equal("abc123", result.Data.NextCursor);
        var item = Assert.Single(result.Data.Items);
        Assert.Equal(movieId, item.Id);
        Assert.Equal("Dune: Part Two", item.Title);
        Assert.Equal(new DateOnly(2024, 3, 1), item.ReleaseDateUk);
        Assert.True(item.IsNowPlayingUk);
        Assert.Equal(HttpMethod.Get, handler.LastRequest?.Method);
        Assert.Equal("/api/movies", handler.LastRequest?.RequestUri?.PathAndQuery);
    }

    [Fact]
    public async Task GetMovies_ShouldReturnItemsWithNoCursor_WhenApiReturns200WithNoCursor()
    {
        var ct = TestContext.Current.CancellationToken;
        var movieId = Guid.NewGuid();
        var json = $$"""
            {
                "items": [{{MovieSummaryJson(movieId)}}],
                "hasMore": false,
                "nextCursor": null
            }
            """;
        var (service, handler) = CreateService((_, _) => JsonResponse(HttpStatusCode.OK, json));

        var result = await service.GetMovies(ct: ct);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Data);
        Assert.False(result.Data.HasMore);
        Assert.Null(result.Data.NextCursor);
        Assert.Single(result.Data.Items);
        Assert.Equal(HttpMethod.Get, handler.LastRequest?.Method);
        Assert.Equal("/api/movies", handler.LastRequest?.RequestUri?.PathAndQuery);
    }

    [Theory]
    [InlineData(10, null, null, "/api/movies?limit=10")]
    [InlineData(null, "abc+123", null, "/api/movies?cursor=abc%2B123")]
    [InlineData(null, null, "Dune: Part Two", "/api/movies?search=Dune%3A%20Part%20Two")]
    [InlineData(null, null, "   ", "/api/movies")]
    [InlineData(20, "next_cursor", "a&b", "/api/movies?limit=20&cursor=next_cursor&search=a%26b")]
    public async Task GetMovies_ShouldBuildQueryString_WhenParametersProvided(
        int? limit,
        string? cursor,
        string? search,
        string expectedPathAndQuery)
    {
        var ct = TestContext.Current.CancellationToken;
        var json = """{"items":[],"hasMore":false,"nextCursor":null}""";
        var (service, handler) = CreateService((_, _) => JsonResponse(HttpStatusCode.OK, json));

        var result = await service.GetMovies(limit, cursor, search, ct);

        Assert.True(result.IsSuccess);
        Assert.Equal(expectedPathAndQuery, handler.LastRequest?.RequestUri?.PathAndQuery);
    }

    [Fact]
    public async Task GetMovies_ShouldReturnBadRequestWithErrors_WhenApiReturns400()
    {
        var ct = TestContext.Current.CancellationToken;
        var problemJson = """
            {
                "title": "One or more validation errors occurred.",
                "status": 400,
                "errors": {
                    "Limit": ["'Limit' must be between 1 and 100."]
                }
            }
            """;
        var (service, _) = CreateService((_, _) => ProblemResponse(HttpStatusCode.BadRequest, problemJson));

        var result = await service.GetMovies(limit: 0, ct: ct);

        Assert.False(result.IsSuccess);
        Assert.Equal(HttpStatusCode.BadRequest, result.StatusCode);
        Assert.NotNull(result.ValidationErrors);
        Assert.Contains("Limit", result.ValidationErrors.Keys);
    }

    [Fact]
    public async Task GetMovies_ShouldReturnFail_WhenApiReturns500()
    {
        var ct = TestContext.Current.CancellationToken;
        var (service, _) = CreateService((_, _) => new HttpResponseMessage(HttpStatusCode.InternalServerError));

        var result = await service.GetMovies(ct: ct);

        Assert.False(result.IsSuccess);
        Assert.Equal(HttpStatusCode.InternalServerError, result.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task GetMovies_ShouldReturnFailure_WhenHttpRequestExceptionThrown()
    {
        var ct = TestContext.Current.CancellationToken;
        var (service, _) = CreateService((_, _) => throw new HttpRequestException("Connection refused"));

        var result = await service.GetMovies(ct: ct);

        Assert.False(result.IsSuccess);
        Assert.Null(result.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task GetMovies_ShouldThrowOperationCanceled_WhenCancellationTokenIsCancelled()
    {
        var ct = new CancellationToken(canceled: true);
        var (service, _) = CreateService((_, token) =>
        {
            token.ThrowIfCancellationRequested();
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.GetMovies(ct: ct));
    }

    [Fact]
    public async Task GetMovie_ShouldReturnSuccessWithMovie_WhenApiReturns200()
    {
        var ct = TestContext.Current.CancellationToken;
        var movieId = Guid.NewGuid();
        var (service, handler) = CreateService((_, _) => JsonResponse(HttpStatusCode.OK, MovieDetailsJson(movieId)));

        var result = await service.GetMovie(movieId, ct);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Data);
        Assert.Equal(movieId, result.Data.Id);
        Assert.Equal("Dune: Part Two", result.Data.Title);
        Assert.Equal("Paul Atreides unites with the Fremen.", result.Data.Overview);
        Assert.Equal(166, result.Data.RuntimeMinutes);
        Assert.Equal(HttpMethod.Get, handler.LastRequest?.Method);
        Assert.Equal($"/api/movies/{movieId}", handler.LastRequest?.RequestUri?.PathAndQuery);
    }

    [Fact]
    public async Task GetMovie_ShouldReturn404WithNoMovie_WhenApiReturns404()
    {
        var ct = TestContext.Current.CancellationToken;
        var (service, _) = CreateService((_, _) => new HttpResponseMessage(HttpStatusCode.NotFound));

        var result = await service.GetMovie(Guid.NewGuid(), ct);

        Assert.False(result.IsSuccess);
        Assert.Equal(HttpStatusCode.NotFound, result.StatusCode);
        Assert.Null(result.Data);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task GetMovie_ShouldReturnFail_WhenApiReturns500()
    {
        var ct = TestContext.Current.CancellationToken;
        var (service, _) = CreateService((_, _) => new HttpResponseMessage(HttpStatusCode.InternalServerError));

        var result = await service.GetMovie(Guid.NewGuid(), ct);

        Assert.False(result.IsSuccess);
        Assert.Equal(HttpStatusCode.InternalServerError, result.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task GetMovie_ShouldReturnFailure_WhenHttpRequestExceptionThrown()
    {
        var ct = TestContext.Current.CancellationToken;
        var (service, _) = CreateService((_, _) => throw new HttpRequestException("Network error"));

        var result = await service.GetMovie(Guid.NewGuid(), ct);

        Assert.False(result.IsSuccess);
        Assert.Null(result.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task GetMovie_ShouldThrowOperationCanceled_WhenCancellationTokenIsCancelled()
    {
        var ct = new CancellationToken(canceled: true);
        var (service, _) = CreateService((_, token) =>
        {
            token.ThrowIfCancellationRequested();
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.GetMovie(Guid.NewGuid(), ct));
    }

    private static (MovieService Service, StubHttpMessageHandler Handler) CreateService(
        Func<HttpRequestMessage, CancellationToken, HttpResponseMessage> responder)
    {
        var handler = new StubHttpMessageHandler((req, ct) => Task.FromResult(responder(req, ct)));
        var client = new HttpClient(handler)
        {
            BaseAddress = TestBaseUri
        };
        return (new MovieService(client), handler);
    }

    private static string MovieSummaryJson(Guid movieId) => $$"""
        {
            "id": "{{movieId}}",
            "title": "Dune: Part Two",
            "posterUrl": "https://image.tmdb.org/t/p/w500/poster.jpg",
            "releaseDateUk": "2024-03-01",
            "tmdbVoteAverage": 8.3,
            "tmdbVoteCount": 5200,
            "isNowPlayingUk": true
        }
        """;

    private static string MovieDetailsJson(Guid movieId) => $$"""
        {
            "id": "{{movieId}}",
            "title": "Dune: Part Two",
            "overview": "Paul Atreides unites with the Fremen.",
            "posterUrl": "https://image.tmdb.org/t/p/w500/poster.jpg",
            "releaseDateUk": "2024-03-01",
            "runtimeMinutes": 166,
            "tmdbVoteAverage": 8.3,
            "tmdbVoteCount": 5200,
            "isNowPlayingUk": true
        }
        """;

    private static HttpResponseMessage JsonResponse(HttpStatusCode statusCode, string json) =>
        new(statusCode)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    private static HttpResponseMessage ProblemResponse(HttpStatusCode statusCode, string json) =>
        new(statusCode)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/problem+json")
        };
}
