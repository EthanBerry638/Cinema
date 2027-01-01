using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Cinema.Api.DTOs;
using Cinema.Api.Services;

namespace Cinema.Api.Tests.UnitTests.ServiceTests;

public sealed class TmdbClientTests
{
    private static readonly Uri TestBaseUri = new("https://tmdb.test/3/");

    private static readonly Dictionary<string, Func<TmdbClient, CancellationToken, Task<TmdbResult<object>>>>
        EndpointInvokers = new()
        {
            [nameof(TmdbClient.GetNowPlaying)] = async (c, ct) => ToObjectResult(await c.GetNowPlaying(1, ct)),
            [nameof(TmdbClient.GetUpcoming)] = async (c, ct) => ToObjectResult(await c.GetUpcoming(1, ct)),
            [nameof(TmdbClient.GetMovieDetails)] = async (c, ct) => ToObjectResult(await c.GetMovieDetails(550, ct))
        };

    public static TheoryData<string> Endpoints => new(EndpointInvokers.Keys);

    public static TheoryData<string, HttpStatusCode> EndpointsWithUnexpectedStatusCodes
    {
        get
        {
            HttpStatusCode[] statusCodes =
            [
                HttpStatusCode.InternalServerError,
                HttpStatusCode.BadGateway,
                HttpStatusCode.ServiceUnavailable,
                HttpStatusCode.GatewayTimeout
            ];
            var data = new TheoryData<string, HttpStatusCode>();

            foreach (var endpoint in EndpointInvokers.Keys)
            {
                foreach (var statusCode in statusCodes)
                {
                    data.Add(endpoint, statusCode);
                }
            }

            return data;
        }
    }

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
    public async Task GetMovieDetails_ShouldReturnOKAndMapFields_WhenTmdbReturns200()
    {
        const string json = """
            {
                "id": 550,
                "title": "Fight Club",
                "overview": "An insomniac office worker.",
                "poster_path": "/poster.jpg",
                "release_date": "1999-11-12",
                "vote_average": 8.4,
                "vote_count": 29000,
                "runtime": 139,
                "release_dates": {
                    "results": [
                        {
                            "iso_3166_1": "GB",
                            "release_dates": [
                                {
                                    "release_date": "1999-11-12T00:00:00.000Z",
                                    "type": 3
                                }
                            ]
                        }
                    ]
                }
            }
            """;
        var expectedDetails = new TmdbMovieDetailsResponse(
            Id: 550,
            Title: "Fight Club",
            Overview: "An insomniac office worker.",
            PosterPath: "/poster.jpg",
            ReleaseDate: "1999-11-12",
            VoteAverage: 8.4M,
            VoteCount: 29000,
            Runtime: 139,
            ReleaseDates: null);
        var expectedReleaseDateEntry = new TmdbReleaseDateEntryResponse(
            ReleaseDate: "1999-11-12T00:00:00.000Z",
            Type: 3);
        var (client, handler) = CreateClient((_, _) => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        });

        var result = await client.GetMovieDetails(550, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(expectedDetails, result.Data with { ReleaseDates = null });
        Assert.NotNull(result.Data.ReleaseDates);
        var country = Assert.Single(result.Data.ReleaseDates.Results);
        Assert.Equal("GB", country.Iso31661);
        Assert.Equal(expectedReleaseDateEntry, Assert.Single(country.ReleaseDates));
        Assert.Equal(HttpMethod.Get, handler.LastRequest?.Method);
        Assert.Equal(
            new Uri(TestBaseUri, "movie/550?append_to_response=release_dates"),
            handler.LastRequest?.RequestUri);
    }

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task TmdbClient_ShouldReturnNotFoundWithNullData_WhenTmdbReturns404(string endpoint)
    {
        var ct = TestContext.Current.CancellationToken;
        var (client, _) = CreateClient((_, _) => new HttpResponseMessage(HttpStatusCode.NotFound));

        var result = await EndpointInvokers[endpoint](client, ct);

        Assert.False(result.IsSuccess);
        Assert.Equal(TmdbStatus.NotFound, result.Status);
        Assert.Null(result.Data);
        Assert.Null(result.RetryAfter);
    }

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task TmdbClient_ShouldReturnUnauthorizedWithNullData_WhenTmdbReturns401(string endpoint)
    {
        var ct = TestContext.Current.CancellationToken;
        var (client, _) = CreateClient((_, _) => new HttpResponseMessage(HttpStatusCode.Unauthorized));

        var result = await EndpointInvokers[endpoint](client, ct);

        Assert.False(result.IsSuccess);
        Assert.Equal(TmdbStatus.Unauthorized, result.Status);
        Assert.Null(result.Data);
        Assert.Null(result.RetryAfter);
    }

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task TmdbClient_ShouldReturnRateLimitedWithNullRetryAfter_When429HasNoRetryAfterHeader(
        string endpoint)
    {
        var ct = TestContext.Current.CancellationToken;
        var (client, _) = CreateClient((_, _) => new HttpResponseMessage(HttpStatusCode.TooManyRequests));

        var result = await EndpointInvokers[endpoint](client, ct);

        Assert.False(result.IsSuccess);
        Assert.Equal(TmdbStatus.RateLimited, result.Status);
        Assert.Null(result.Data);
        Assert.Null(result.RetryAfter);
    }

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task TmdbClient_ShouldReturnRateLimitedWithRetryAfter_When429IncludesRetryAfterHeader(
        string endpoint)
    {
        var ct = TestContext.Current.CancellationToken;
        var retryAfter = TimeSpan.FromSeconds(5);
        var (client, _) = CreateClient((_, _) =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            response.Headers.RetryAfter = new RetryConditionHeaderValue(retryAfter);
            return response;
        });

        var result = await EndpointInvokers[endpoint](client, ct);

        Assert.False(result.IsSuccess);
        Assert.Equal(TmdbStatus.RateLimited, result.Status);
        Assert.Null(result.Data);
        Assert.Equal(retryAfter, result.RetryAfter);
    }

    [Theory]
    [MemberData(nameof(EndpointsWithUnexpectedStatusCodes))]
    public async Task TmdbClient_ShouldThrowHttpRequestException_WhenTmdbReturnsUnexpectedCodes(
        string endpoint,
        HttpStatusCode statusCode)
    {
        var ct = TestContext.Current.CancellationToken;
        var (client, _) = CreateClient((_, _) => new HttpResponseMessage(statusCode));

        await Assert.ThrowsAsync<HttpRequestException>(() => EndpointInvokers[endpoint](client, ct));
    }

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task TmdbClient_ShouldThrowInvalidOperationException_When200IsReturnedWithNullData(string endpoint)
    {
        var ct = TestContext.Current.CancellationToken;
        var (client, _) = CreateClient((_, _) => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("null", Encoding.UTF8, "application/json")
        });

        await Assert.ThrowsAsync<InvalidOperationException>(() => EndpointInvokers[endpoint](client, ct));
    }

    private static TmdbResult<object> ToObjectResult<T>(TmdbResult<T> result) =>
        new(result.Status, result.Data, result.RetryAfter);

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
