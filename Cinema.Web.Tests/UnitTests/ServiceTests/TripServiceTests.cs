using System.Net;
using System.Text;
using Cinema.Web.DTOs;
using Cinema.Web.Models;
using Cinema.Web.Services;
using Cinema.Web.Tests.Fakes;

namespace Cinema.Web.Tests.UnitTests.ServiceTests;

public sealed class TripServiceTests
{
    private static readonly Uri TestBaseUri = new("https://test.local/");

    [Fact]
    public async Task MyTrips_ShouldReturnSuccessWithData_WhenApiReturns200()
    {
        var ct = TestContext.Current.CancellationToken;
        var tripId = Guid.NewGuid();
        var json = $$"""
            {
                "items": [{{TripJson(tripId, Format.Imax)}}],
                "hasMore": true,
                "nextCursor": "abc123"
            }
            """;
        var (service, handler) = CreateService((_, _) => JsonResponse(HttpStatusCode.OK, json));

        var result = await service.MyTrips(ct: ct);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Data);
        Assert.True(result.Data.HasMore);
        Assert.Equal("abc123", result.Data.NextCursor);
        var item = Assert.Single(result.Data.Items);
        Assert.Equal(tripId, item.Id);
        Assert.Equal(Format.Imax, item.Format);
        Assert.Equal(HttpMethod.Get, handler.LastRequest?.Method);
        Assert.Equal("/api/me/trips", handler.LastRequest?.RequestUri?.PathAndQuery);
    }

    [Theory]
    [InlineData(10, null, "/api/me/trips?limit=10")]
    [InlineData(null, "abc+123", "/api/me/trips?cursor=abc%2B123")]
    [InlineData(20, "next_cursor", "/api/me/trips?limit=20&cursor=next_cursor")]
    public async Task MyTrips_ShouldBuildQueryString_WhenLimitOrCursorProvided(
        int? limit,
        string? cursor,
        string expectedPathAndQuery)
    {
        var ct = TestContext.Current.CancellationToken;
        var json = """{"items":[],"hasMore":false,"nextCursor":null}""";
        var (service, handler) = CreateService((_, _) => JsonResponse(HttpStatusCode.OK, json));

        var result = await service.MyTrips(limit, cursor, ct);

        Assert.True(result.IsSuccess);
        Assert.Equal(expectedPathAndQuery, handler.LastRequest?.RequestUri?.PathAndQuery);
    }

    [Fact]
    public async Task MyTrips_ShouldReturnValidationErrors_WhenApiReturns400()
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

        var result = await service.MyTrips(limit: 0, ct: ct);

        Assert.False(result.IsSuccess);
        Assert.Equal(HttpStatusCode.BadRequest, result.StatusCode);
        Assert.NotNull(result.ValidationErrors);
        Assert.Contains("Limit", result.ValidationErrors.Keys);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task MyTrips_ShouldReturnFailure_WhenApiReturnsErrorStatus(HttpStatusCode statusCode)
    {
        var ct = TestContext.Current.CancellationToken;
        var (service, _) = CreateService((_, _) => new HttpResponseMessage(statusCode));

        var result = await service.MyTrips(ct: ct);

        Assert.False(result.IsSuccess);
        Assert.Equal(statusCode, result.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task MyTrips_ShouldReturnFailure_WhenResponseJsonIsInvalid()
    {
        var ct = TestContext.Current.CancellationToken;
        var (service, _) = CreateService((_, _) => JsonResponse(HttpStatusCode.OK, "not-json"));

        var result = await service.MyTrips(ct: ct);

        Assert.False(result.IsSuccess);
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task MyTrips_ShouldReturnFailure_WhenHttpRequestExceptionThrown()
    {
        var ct = TestContext.Current.CancellationToken;
        var (service, _) = CreateService((_, _) => throw new HttpRequestException("Connection refused"));

        var result = await service.MyTrips(ct: ct);

        Assert.False(result.IsSuccess);
        Assert.Null(result.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task MyTrips_ShouldThrowOperationCanceled_WhenCancellationTokenIsCancelled()
    {
        var ct = new CancellationToken(canceled: true);
        var (service, _) = CreateService((_, token) =>
        {
            token.ThrowIfCancellationRequested();
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.MyTrips(ct: ct));
    }

    [Fact]
    public async Task GetTrip_ShouldReturnSuccessWithData_WhenApiReturns200()
    {
        var ct = TestContext.Current.CancellationToken;
        var tripId = Guid.NewGuid();
        var (service, handler) = CreateService((_, _) => JsonResponse(HttpStatusCode.OK, TripJson(tripId)));

        var result = await service.GetTrip(tripId, ct);

        Assert.True(result.IsSuccess);
        Assert.Equal(tripId, result.Data?.Id);
        Assert.Equal(HttpMethod.Get, handler.LastRequest?.Method);
        Assert.Equal($"/api/trips/{tripId}", handler.LastRequest?.RequestUri?.PathAndQuery);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task GetTrip_ShouldReturnFailure_WhenApiReturnsErrorStatus(HttpStatusCode statusCode)
    {
        var ct = TestContext.Current.CancellationToken;
        var (service, _) = CreateService((_, _) => new HttpResponseMessage(statusCode));

        var result = await service.GetTrip(Guid.NewGuid(), ct);

        Assert.False(result.IsSuccess);
        Assert.Equal(statusCode, result.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task GetTrip_ShouldReturnFailure_WhenHttpRequestExceptionThrown()
    {
        var ct = TestContext.Current.CancellationToken;
        var (service, _) = CreateService((_, _) => throw new HttpRequestException("Network error"));

        var result = await service.GetTrip(Guid.NewGuid(), ct);

        Assert.False(result.IsSuccess);
        Assert.Null(result.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task CreateTrip_ShouldReturnSuccessWithData_WhenApiReturns201()
    {
        var ct = TestContext.Current.CancellationToken;
        var tripId = Guid.NewGuid();
        var request = new CreateTripRequest(Guid.NewGuid(), "BFI IMAX", Format.FourDx);
        var (service, handler) = CreateService((_, _) => JsonResponse(HttpStatusCode.Created, TripJson(tripId)));

        var result = await service.CreateTrip(request, ct);

        Assert.True(result.IsSuccess);
        Assert.Equal(tripId, result.Data?.Id);
        Assert.Equal(HttpMethod.Post, handler.LastRequest?.Method);
        Assert.Equal("/api/trips", handler.LastRequest?.RequestUri?.PathAndQuery);
    }

    [Fact]
    public async Task CreateTrip_ShouldReturnValidationErrors_WhenApiReturns400()
    {
        var ct = TestContext.Current.CancellationToken;
        var problemJson = """
            {
                "title": "One or more validation errors occurred.",
                "status": 400,
                "errors": {
                    "CinemaName": ["'Cinema Name' must not be empty."]
                }
            }
            """;
        var (service, _) = CreateService((_, _) => ProblemResponse(HttpStatusCode.BadRequest, problemJson));

        var result = await service.CreateTrip(new CreateTripRequest(Guid.NewGuid(), "", Format.Standard), ct);

        Assert.False(result.IsSuccess);
        Assert.Equal(HttpStatusCode.BadRequest, result.StatusCode);
        Assert.NotNull(result.ValidationErrors);
        Assert.Contains("CinemaName", result.ValidationErrors.Keys);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task CreateTrip_ShouldReturnFailure_WhenApiReturnsErrorStatus(HttpStatusCode statusCode)
    {
        var ct = TestContext.Current.CancellationToken;
        var (service, _) = CreateService((_, _) => new HttpResponseMessage(statusCode));

        var result = await service.CreateTrip(new CreateTripRequest(Guid.NewGuid(), "Odeon", Format.Standard), ct);

        Assert.False(result.IsSuccess);
        Assert.Equal(statusCode, result.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task CreateTrip_ShouldReturnFailure_WhenHttpRequestExceptionThrown()
    {
        var ct = TestContext.Current.CancellationToken;
        var (service, _) = CreateService((_, _) => throw new HttpRequestException("Network error"));

        var result = await service.CreateTrip(new CreateTripRequest(Guid.NewGuid(), "Odeon", Format.Standard), ct);

        Assert.False(result.IsSuccess);
        Assert.Null(result.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task UpdateTrip_ShouldReturnSuccessWithData_WhenApiReturns200()
    {
        var ct = TestContext.Current.CancellationToken;
        var tripId = Guid.NewGuid();
        var request = new UpdateTripRequest(
            Guid.NewGuid(),
            "Vue West End",
            Format.ScreenX,
            new DateTime(2026, 12, 12, 19, 30, 0, DateTimeKind.Utc));
        var (service, handler) = CreateService((_, _) => JsonResponse(HttpStatusCode.OK, TripJson(tripId)));

        var result = await service.UpdateTrip(tripId, request, ct);

        Assert.True(result.IsSuccess);
        Assert.Equal(tripId, result.Data?.Id);
        Assert.Equal(HttpMethod.Put, handler.LastRequest?.Method);
        Assert.Equal($"/api/trips/{tripId}", handler.LastRequest?.RequestUri?.PathAndQuery);
    }

    [Fact]
    public async Task UpdateTrip_ShouldReturnValidationErrors_WhenApiReturns400()
    {
        var ct = TestContext.Current.CancellationToken;
        var problemJson = """
            {
                "title": "One or more validation errors occurred.",
                "status": 400,
                "errors": {
                    "PricePaid": ["'Price Paid' must be between 0 and 9999.99."]
                }
            }
            """;
        var (service, _) = CreateService((_, _) => ProblemResponse(HttpStatusCode.BadRequest, problemJson));
        var request = new UpdateTripRequest(
            Guid.NewGuid(),
            "Odeon",
            Format.Standard,
            new DateTime(2026, 12, 12, 19, 30, 0, DateTimeKind.Utc),
            PricePaid: -1M);

        var result = await service.UpdateTrip(Guid.NewGuid(), request, ct);

        Assert.False(result.IsSuccess);
        Assert.Equal(HttpStatusCode.BadRequest, result.StatusCode);
        Assert.NotNull(result.ValidationErrors);
        Assert.Contains("PricePaid", result.ValidationErrors.Keys);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task UpdateTrip_ShouldReturnFailure_WhenApiReturnsErrorStatus(HttpStatusCode statusCode)
    {
        var ct = TestContext.Current.CancellationToken;
        var (service, _) = CreateService((_, _) => new HttpResponseMessage(statusCode));
        var request = new UpdateTripRequest(
            Guid.NewGuid(),
            "Odeon",
            Format.Standard,
            new DateTime(2026, 12, 12, 19, 30, 0, DateTimeKind.Utc));

        var result = await service.UpdateTrip(Guid.NewGuid(), request, ct);

        Assert.False(result.IsSuccess);
        Assert.Equal(statusCode, result.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task UpdateTrip_ShouldReturnFailure_WhenHttpRequestExceptionThrown()
    {
        var ct = TestContext.Current.CancellationToken;
        var (service, _) = CreateService((_, _) => throw new HttpRequestException("Network error"));
        var request = new UpdateTripRequest(
            Guid.NewGuid(),
            "Odeon",
            Format.Standard,
            new DateTime(2026, 12, 12, 19, 30, 0, DateTimeKind.Utc));

        var result = await service.UpdateTrip(Guid.NewGuid(), request, ct);

        Assert.False(result.IsSuccess);
        Assert.Null(result.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task DeleteTrip_ShouldReturnSuccess_WhenApiReturns204()
    {
        var ct = TestContext.Current.CancellationToken;
        var tripId = Guid.NewGuid();
        var (service, handler) = CreateService((_, _) => new HttpResponseMessage(HttpStatusCode.NoContent));

        var result = await service.DeleteTrip(tripId, ct);

        Assert.True(result.IsSuccess);
        Assert.Equal(HttpMethod.Delete, handler.LastRequest?.Method);
        Assert.Equal($"/api/trips/{tripId}", handler.LastRequest?.RequestUri?.PathAndQuery);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task DeleteTrip_ShouldReturnFailure_WhenApiReturnsErrorStatus(HttpStatusCode statusCode)
    {
        var ct = TestContext.Current.CancellationToken;
        var (service, _) = CreateService((_, _) => new HttpResponseMessage(statusCode));

        var result = await service.DeleteTrip(Guid.NewGuid(), ct);

        Assert.False(result.IsSuccess);
        Assert.Equal(statusCode, result.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task DeleteTrip_ShouldReturnFailure_WhenHttpRequestExceptionThrown()
    {
        var ct = TestContext.Current.CancellationToken;
        var (service, _) = CreateService((_, _) => throw new HttpRequestException("Network error"));

        var result = await service.DeleteTrip(Guid.NewGuid(), ct);

        Assert.False(result.IsSuccess);
        Assert.Null(result.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    private static (TripService Service, StubHttpMessageHandler Handler) CreateService(
        Func<HttpRequestMessage, CancellationToken, HttpResponseMessage> responder)
    {
        var handler = new StubHttpMessageHandler((req, ct) => Task.FromResult(responder(req, ct)));
        var client = new HttpClient(handler)
        {
            BaseAddress = TestBaseUri
        };
        return (new TripService(client), handler);
    }

    private static string TripJson(Guid tripId, Format format = Format.Dolby) => $$"""
        {
            "id": "{{tripId}}",
            "movieId": "{{Guid.NewGuid()}}",
            "title": "Dune: Part Two",
            "posterUrl": null,
            "watchedAt": "2026-12-12T19:30:00Z",
            "cinemaName": "Odeon",
            "format": "{{format}}",
            "pricePaid": null,
            "notes": null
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
