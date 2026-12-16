using System.Net;
using System.Text;
using Cinema.Api.DTOs;
using Cinema.Api.Services;

namespace Cinema.Api.Tests.UnitTests.ServiceTests;

public sealed class TmdbClientTests
{
    private static readonly Uri TestBaseUri = new("https://tmdb.test/3/");

    [Fact]
    public async Task GetNowPlaying_ShouldReturnOKAndMapFields_WhenTmdbReturns200()
    {
        const string json = """
            {
                "page": 2,
                "results": [
                    {
                        "id": 550,
                        "title": "Fight Club",
                        "overview": "An insomniac office worker.",
                        "poster_path": "/poster.jpg",
                        "release_date": "1999-11-12",
                        "vote_average": 8.4,
                        "vote_count": 29000
                    }
                ],
                "total_pages": 5
            }
            """;
        var expectedMovie = new TmdbMovieResponse(
            Id: 550,
            Title: "Fight Club",
            Overview: "An insomniac office worker.",
            PosterPath: "/poster.jpg",
            ReleaseDate: "1999-11-12",
            VoteAverage: 8.4M,
            VoteCount: 29000);
        var (client, handler) = CreateClient((_, _) => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        });

        var result = await client.GetNowPlaying(2, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Data.Page);
        Assert.Equal(5, result.Data.TotalPages);
        Assert.Equal(expectedMovie, Assert.Single(result.Data.Results));
        Assert.Equal(HttpMethod.Get, handler.LastRequest?.Method);
        Assert.Equal(new Uri(TestBaseUri, "movie/now_playing?region=GB&page=2"), handler.LastRequest?.RequestUri);
    }

    [Fact]
    public async Task GetNowPlaying_ShouldReturnNotFoundWithNullData_WhenTmdbReturns404()
    {
        var ct = TestContext.Current.CancellationToken;
        var (client, _) = CreateClient((_, _) => new HttpResponseMessage(HttpStatusCode.NotFound));

        var result = await client.GetNowPlaying(1, ct);

        Assert.False(result.IsSuccess);
        Assert.Equal(TmdbStatus.NotFound, result.Status);
        Assert.Null(result.Data);
    }

    [Fact]
    public async Task GetNowPlaying_ShouldReturnUnauthorizedWithNullData_WhenTmdbReturns401()
    {
        var ct = TestContext.Current.CancellationToken;
        var (client, _) = CreateClient((_, _) => new HttpResponseMessage(HttpStatusCode.Unauthorized));

        var result = await client.GetNowPlaying(1, ct);

        Assert.False(result.IsSuccess);
        Assert.Equal(TmdbStatus.Unauthorized, result.Status);
        Assert.Null(result.Data);
    }

    [Fact]
    public async Task GetNowPlaying_ShouldReturnRateLimitedWithNullData_WhenTmdbReturns429()
    {
        var ct = TestContext.Current.CancellationToken;
        var (client, _) = CreateClient((_, _) => new HttpResponseMessage(HttpStatusCode.TooManyRequests));

        var result = await client.GetNowPlaying(1, ct);

        Assert.False(result.IsSuccess);
        Assert.Equal(TmdbStatus.RateLimited, result.Status);
        Assert.Null(result.Data);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.GatewayTimeout)]
    public async Task GetNowPlaying_ShouldThrowHttpRequestException_WhenTmdbReturnsUnexpectedCodes(
        HttpStatusCode statusCode)
    {
        var ct = TestContext.Current.CancellationToken;
        var (client, _) = CreateClient((_, _) => new HttpResponseMessage(statusCode));

        await Assert.ThrowsAsync<HttpRequestException>(() => client.GetNowPlaying(1, ct));
    }

    [Fact]
    public async Task GetNowPlaying_ShouldThrowInvalidOperationException_When200IsReturnedWithNullData()
    {
        var ct = TestContext.Current.CancellationToken;
        var (client, _) = CreateClient((_, _) => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("null", Encoding.UTF8, "application/json")
        });

        await Assert.ThrowsAsync<InvalidOperationException>(() => client.GetNowPlaying(1, ct));
    }

    [Fact]
    public async Task GetUpcoming_ShouldReturnOKAndMapFields_WhenTmdbReturns200()
    {
        const string json = """
            {
                "page": 2,
                "results": [
                    {
                        "id": 693134,
                        "title": "Dune: Part Two",
                        "overview": "Follow the mythic journey of Paul Atreides.",
                        "poster_path": "/dune2.jpg",
                        "release_date": "2024-03-01",
                        "vote_average": 8.2,
                        "vote_count": 5400
                    }
                ],
                "total_pages": 4
            }
            """;
        var expectedMovie = new TmdbMovieResponse(
            Id: 693134,
            Title: "Dune: Part Two",
            Overview: "Follow the mythic journey of Paul Atreides.",
            PosterPath: "/dune2.jpg",
            ReleaseDate: "2024-03-01",
            VoteAverage: 8.2M,
            VoteCount: 5400);
        var (client, handler) = CreateClient((_, _) => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        });

        var result = await client.GetUpcoming(2, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Data.Page);
        Assert.Equal(4, result.Data.TotalPages);
        Assert.Equal(expectedMovie, Assert.Single(result.Data.Results));
        Assert.Equal(HttpMethod.Get, handler.LastRequest?.Method);
        Assert.Equal(new Uri(TestBaseUri, "movie/upcoming?region=GB&page=2"), handler.LastRequest?.RequestUri);
    }

    [Fact]
    public async Task GetUpcoming_ShouldReturnNotFoundWithNullData_WhenTmdbReturns404()
    {
        var ct = TestContext.Current.CancellationToken;
        var (client, _) = CreateClient((_, _) => new HttpResponseMessage(HttpStatusCode.NotFound));

        var result = await client.GetUpcoming(1, ct);

        Assert.False(result.IsSuccess);
        Assert.Equal(TmdbStatus.NotFound, result.Status);
        Assert.Null(result.Data);
    }

    [Fact]
    public async Task GetUpcoming_ShouldReturnUnauthorizedWithNullData_WhenTmdbReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        var (client, _) = CreateClient((_, _) => new HttpResponseMessage(HttpStatusCode.Unauthorized));

        var result = await client.GetUpcoming(1, ct);

        Assert.False(result.IsSuccess);
        Assert.Equal(TmdbStatus.Unauthorized, result.Status);
        Assert.Null(result.Data);
    }

    [Fact]
    public async Task GetUpcoming_ShouldReturnRateLimitedWithNullData_WhenTmdbReturns429()
    {
        var ct = TestContext.Current.CancellationToken;
        var (client, _) = CreateClient((_, _) => new HttpResponseMessage(HttpStatusCode.TooManyRequests));

        var result = await client.GetUpcoming(1, ct);

        Assert.False(result.IsSuccess);
        Assert.Equal(TmdbStatus.RateLimited, result.Status);
        Assert.Null(result.Data);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.GatewayTimeout)]
    public async Task GetUpcoming_ShouldThrowHttpRequestException_WhenTmdbReturnsUnexpectedCodes(
        HttpStatusCode statusCode)
    {
        var ct = TestContext.Current.CancellationToken;
        var (client, _) = CreateClient((_, _) => new HttpResponseMessage(statusCode));

        await Assert.ThrowsAsync<HttpRequestException>(() => client.GetUpcoming(1, ct));
    }

    [Fact]
    public async Task GetUpcoming_ShouldThrowInvalidOperationException_When200IsReturnedWithNullData()
    {
        var ct = TestContext.Current.CancellationToken;
        var (client, _) = CreateClient((_, _) => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("null", Encoding.UTF8, "application/json")
        });

        await Assert.ThrowsAsync<InvalidOperationException>(() => client.GetUpcoming(1, ct));
    }

    private static (TmdbClient Client, StubHttpMessageHandler Handler) CreateClient(
        Func<HttpRequestMessage, CancellationToken, HttpResponseMessage> responder)
    {
        var handler = new StubHttpMessageHandler((req, ct) => Task.FromResult(responder(req, ct)));
        var client = new HttpClient(handler)
        {
            BaseAddress = TestBaseUri
        };
        return (new TmdbClient(client), handler);
    }
}
