using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Bunit;
using Cinema.Web.Components.Pages;
using Cinema.Web.DTOs;
using Cinema.Web.Models;
using Cinema.Web.Services;
using Cinema.Web.Tests.Fakes;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Cinema.Web.Tests.UnitTests.ComponentTests;

public sealed class CreateTripTests : BunitContext
{
    private static readonly Uri TestBaseUri = new("https://test.local/");
    private static readonly DateTimeOffset Now = new(2026, 12, 13, 19, 30, 0, TimeSpan.Zero);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly FixedTimeProvider _timeProvider = new(Now);

    private NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();

    public CreateTripTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<TimeProvider>(_timeProvider);
    }

    [Fact]
    public async Task CreateTrip_ShouldPrefillAndLockMovie_WhenMovieIdQueryParameterProvided()
    {
        var movieId = Guid.NewGuid();
        var movieHandler = RegisterMovieService((_, _) =>
            JsonResponse(HttpStatusCode.OK, MovieDetailsJson(movieId, "Sinners")));
        CreateTripRequest? sentRequest = null;
        RegisterTripHandler(async (req, ct) =>
        {
            sentRequest = await req.Content!.ReadFromJsonAsync<CreateTripRequest>(
                JsonOptions, ct);
            return JsonResponse(HttpStatusCode.Created, TripJson(Guid.NewGuid(), movieId));
        });
        Navigation.NavigateTo($"/trips/new?movieId={movieId}");

        var cut = Render<CreateTrip>();

        Assert.Equal($"/api/movies/{movieId}", movieHandler.LastRequest?.RequestUri?.PathAndQuery);
        Assert.Equal("Create trip for Sinners", cut.Find("h1").TextContent);
        Assert.Contains("Sinners", cut.Markup);
        Assert.Empty(cut.FindAll("input[type='search']"));

        await cut.Find("input[type='text']").ChangeAsync("BFI IMAX");
        await cut.Find("form").SubmitAsync();

        Assert.NotNull(sentRequest);
        Assert.Equal(movieId, sentRequest.MovieId);
    }

    [Fact]
    public async Task CreateTrip_ShouldUpdateHeadingWithMovieTitle_WhenMovieSelectedFromPicker()
    {
        RegisterDefaultMovieList(Guid.NewGuid(), "Dune: Part Two");
        RegisterTripService((_, _) => throw new InvalidOperationException("CreateTrip should not be called."));
        Navigation.NavigateTo("/trips/new");
        var cut = Render<CreateTrip>();

        Assert.Equal("Log a Cinema Trip", cut.Find("h1").TextContent);

        await cut.Find("button[type='button']").ClickAsync();

        Assert.Equal("Create trip for Dune: Part Two", cut.Find("h1").TextContent);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public void CreateTrip_ShouldDisplayErrorAndHideForm_WhenMovieIdQueryParameterFailsToLoad(HttpStatusCode statusCode)
    {
        var movieId = Guid.NewGuid();
        RegisterMovieService((_, _) => new HttpResponseMessage(statusCode));
        RegisterTripService((_, _) => throw new InvalidOperationException("CreateTrip should not be called."));
        Navigation.NavigateTo($"/trips/new?movieId={movieId}");

        var cut = Render<CreateTrip>();
        var alert = cut.Find("[role='alert']");

        Assert.False(string.IsNullOrWhiteSpace(alert.TextContent));
        Assert.Empty(cut.FindAll("form"));
    }

    [Fact]
    public async Task CreateTrip_ShouldDefaultFormatToStandardAndWatchedAtToNowUtc()
    {
        var movieId = Guid.NewGuid();
        RegisterDefaultMovieList(movieId);
        CreateTripRequest? sentRequest = null;
        RegisterTripHandler(async (req, ct) =>
        {
            sentRequest = await req.Content!.ReadFromJsonAsync<CreateTripRequest>(
                JsonOptions, ct);
            return JsonResponse(HttpStatusCode.Created, TripJson(Guid.NewGuid(), movieId));
        });
        Navigation.NavigateTo("/trips/new");
        var cut = Render<CreateTrip>();

        Assert.Equal(nameof(Format.Standard), cut.Find("select").GetAttribute("value"));

        await cut.Find("button[type='button']").ClickAsync();
        await cut.Find("input[type='text']").ChangeAsync("Odeon Luxe");
        await cut.Find("form").SubmitAsync();

        Assert.NotNull(sentRequest);
        Assert.Equal(Format.Standard, sentRequest.Format);
        Assert.NotNull(sentRequest.WatchedAt);
        Assert.Equal(DateTimeKind.Utc, sentRequest.WatchedAt.Value.Kind);
        Assert.Equal(Now.UtcDateTime, sentRequest.WatchedAt.Value);
    }

    [Fact]
    public async Task CreateTrip_ShouldShowValidationErrorAndNotCallApi_WhenMovieNotSelected()
    {
        RegisterDefaultMovieList(Guid.NewGuid());
        var tripHandler = RegisterTripService((_, _) =>
            throw new InvalidOperationException("CreateTrip should not be called."));
        Navigation.NavigateTo("/trips/new");
        var cut = Render<CreateTrip>();

        await cut.Find("input[type='text']").ChangeAsync("BFI IMAX");
        await cut.Find("form").SubmitAsync();

        Assert.Null(tripHandler.LastRequest);
        Assert.NotEmpty(cut.FindAll(".validation-message"));
        Assert.Equal("http://localhost/trips/new", Navigation.Uri);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public async Task CreateTrip_ShouldShowValidationErrorAndNotCallApi_WhenCinemaNameIsInvalid(string cinemaName)
    {
        RegisterDefaultMovieList(Guid.NewGuid());
        var tripHandler = RegisterTripService((_, _) =>
            throw new InvalidOperationException("CreateTrip should not be called."));
        Navigation.NavigateTo("/trips/new");
        var cut = Render<CreateTrip>();

        await cut.Find("button[type='button']").ClickAsync();
        await cut.Find("input[type='text']").ChangeAsync(cinemaName);
        await cut.Find("form").SubmitAsync();

        Assert.Null(tripHandler.LastRequest);
        Assert.NotEmpty(cut.FindAll(".validation-message"));
        Assert.Equal("http://localhost/trips/new", Navigation.Uri);
    }

    [Theory]
    [InlineData("-0.01")]
    [InlineData("10000")]
    public async Task CreateTrip_ShouldShowValidationErrorAndNotCallApi_WhenPricePaidIsOutOfRange(string price)
    {
        RegisterDefaultMovieList(Guid.NewGuid());
        var tripHandler = RegisterTripService((_, _) =>
            throw new InvalidOperationException("CreateTrip should not be called."));
        Navigation.NavigateTo("/trips/new");
        var cut = Render<CreateTrip>();

        await cut.Find("button[type='button']").ClickAsync();
        await cut.Find("input[type='text']").ChangeAsync("BFI IMAX");
        await cut.Find("input[type='number']").ChangeAsync(price);
        await cut.Find("form").SubmitAsync();

        Assert.Null(tripHandler.LastRequest);
        Assert.NotEmpty(cut.FindAll(".validation-message"));
        Assert.Equal("http://localhost/trips/new", Navigation.Uri);
    }

    [Fact]
    public async Task CreateTrip_ShouldShowValidationErrorAndNotCallApi_WhenNotesExceed1000Characters()
    {
        RegisterDefaultMovieList(Guid.NewGuid());
        var tripHandler = RegisterTripService((_, _) =>
            throw new InvalidOperationException("CreateTrip should not be called."));
        Navigation.NavigateTo("/trips/new");
        var cut = Render<CreateTrip>();

        await cut.Find("button[type='button']").ClickAsync();
        await cut.Find("input[type='text']").ChangeAsync("BFI IMAX");
        await cut.Find("textarea").ChangeAsync(new string('a', 1001));
        await cut.Find("form").SubmitAsync();

        Assert.Null(tripHandler.LastRequest);
        Assert.NotEmpty(cut.FindAll(".validation-message"));
        Assert.Equal("http://localhost/trips/new", Navigation.Uri);
    }

    [Fact]
    public async Task CreateTrip_ShouldSendUtcRequestAndNavigateToTrips_WhenFormIsValid()
    {
        var movieId = Guid.NewGuid();
        RegisterDefaultMovieList(movieId);
        CreateTripRequest? sentRequest = null;
        var tripHandler = RegisterTripHandler(async (req, ct) =>
        {
            sentRequest = await req.Content!.ReadFromJsonAsync<CreateTripRequest>(
                JsonOptions, ct);
            return JsonResponse(HttpStatusCode.Created, TripJson(Guid.NewGuid(), movieId));
        });
        Navigation.NavigateTo("/trips/new");
        var cut = Render<CreateTrip>();

        await cut.Find("button[type='button']").ClickAsync();
        await cut.Find("input[type='text']").ChangeAsync("  BFI IMAX  ");
        await cut.Find("select").ChangeAsync(nameof(Format.Imax));
        await cut.Find("input[type='datetime-local']").ChangeAsync("2026-12-20T20:15");
        await cut.Find("input[type='number']").ChangeAsync("22.50");
        await cut.Find("textarea").ChangeAsync("  Great sound!  ");
        await cut.Find("form").SubmitAsync();

        Assert.Equal(HttpMethod.Post, tripHandler.LastRequest?.Method);
        Assert.Equal("/api/trips", tripHandler.LastRequest?.RequestUri?.PathAndQuery);
        Assert.NotNull(sentRequest);
        Assert.Equal(movieId, sentRequest.MovieId);
        Assert.Equal("BFI IMAX", sentRequest.CinemaName);
        Assert.Equal(Format.Imax, sentRequest.Format);
        Assert.Equal(new DateTime(2026, 12, 20, 20, 15, 0, DateTimeKind.Utc), sentRequest.WatchedAt);
        Assert.Equal(DateTimeKind.Utc, sentRequest.WatchedAt!.Value.Kind);
        Assert.Equal(22.50M, sentRequest.PricePaid);
        Assert.Equal("Great sound!", sentRequest.Notes);
        Assert.Equal("http://localhost/trips", Navigation.Uri);
    }

    [Fact]
    public async Task CreateTrip_ShouldSendNullForOptionalFields_WhenPricePaidAndNotesAreBlank()
    {
        var movieId = Guid.NewGuid();
        RegisterDefaultMovieList(movieId);
        CreateTripRequest? sentRequest = null;
        RegisterTripHandler(async (req, ct) =>
        {
            sentRequest = await req.Content!.ReadFromJsonAsync<CreateTripRequest>(
                JsonOptions, ct);
            return JsonResponse(HttpStatusCode.Created, TripJson(Guid.NewGuid(), movieId));
        });
        Navigation.NavigateTo("/trips/new");
        var cut = Render<CreateTrip>();

        await cut.Find("button[type='button']").ClickAsync();
        await cut.Find("input[type='text']").ChangeAsync("Vue West End");
        await cut.Find("textarea").ChangeAsync("   ");
        await cut.Find("form").SubmitAsync();

        Assert.NotNull(sentRequest);
        Assert.Null(sentRequest.PricePaid);
        Assert.Null(sentRequest.Notes);
        Assert.Equal("http://localhost/trips", Navigation.Uri);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task CreateTrip_ShouldDisplayErrorMessage_WhenApiReturnsError(HttpStatusCode statusCode)
    {
        RegisterDefaultMovieList(Guid.NewGuid());
        RegisterTripService((_, _) => statusCode == HttpStatusCode.BadRequest
            ? ProblemResponse(statusCode, """
                {
                    "title": "One or more validation errors occurred.",
                    "status": 400,
                    "errors": {
                        "CinemaName": ["'Cinema Name' must not be empty."]
                    }
                }
                """)
            : new HttpResponseMessage(statusCode));
        Navigation.NavigateTo("/trips/new");
        var cut = Render<CreateTrip>();

        await cut.Find("button[type='button']").ClickAsync();
        await cut.Find("input[type='text']").ChangeAsync("Odeon");
        await cut.Find("form").SubmitAsync();
        var alert = cut.Find("[role='alert']");

        Assert.False(string.IsNullOrWhiteSpace(alert.TextContent));
        Assert.Equal("http://localhost/trips/new", Navigation.Uri);
        Assert.False(cut.Find("button[type='submit']").HasAttribute("disabled"));
    }

    [Fact]
    public async Task CreateTrip_ShouldDisplayErrorMessage_WhenNetworkErrorOccurs()
    {
        RegisterDefaultMovieList(Guid.NewGuid());
        RegisterTripService((_, _) => throw new HttpRequestException("Connection refused"));
        Navigation.NavigateTo("/trips/new");
        var cut = Render<CreateTrip>();

        await cut.Find("button[type='button']").ClickAsync();
        await cut.Find("input[type='text']").ChangeAsync("Odeon");
        await cut.Find("form").SubmitAsync();
        var alert = cut.Find("[role='alert']");

        Assert.False(string.IsNullOrWhiteSpace(alert.TextContent));
        Assert.Equal("http://localhost/trips/new", Navigation.Uri);
    }

    [Fact]
    public async Task CreateTrip_ShouldClearPreviousErrorMessage_WhenSubmittingAgain()
    {
        var movieId = Guid.NewGuid();
        RegisterDefaultMovieList(movieId);
        var attempt = 0;
        var secondResponse = new TaskCompletionSource<HttpResponseMessage>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        RegisterTripHandler((_, _) =>
        {
            attempt++;
            return attempt == 1
                ? Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError))
                : secondResponse.Task;
        });
        Navigation.NavigateTo("/trips/new");
        var cut = Render<CreateTrip>();

        await cut.Find("button[type='button']").ClickAsync();
        await cut.Find("input[type='text']").ChangeAsync("Odeon");
        await cut.Find("form").SubmitAsync();

        Assert.Single(cut.FindAll("[role='alert']"));

        var retryTask = cut.Find("form").SubmitAsync();

        Assert.Empty(cut.FindAll("[role='alert']"));

        secondResponse.SetResult(JsonResponse(HttpStatusCode.Created, TripJson(Guid.NewGuid(), movieId)));
        await retryTask;

        Assert.Equal("http://localhost/trips", Navigation.Uri);
    }

    [Fact]
    public async Task CreateTrip_ShouldDisableSubmitButtonAndIgnoreDuplicateSubmits_WhileRequestIsInFlight()
    {
        var movieId = Guid.NewGuid();
        RegisterDefaultMovieList(movieId);
        var requestCount = 0;
        var tcs = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        RegisterTripHandler((_, _) =>
        {
            requestCount++;
            return tcs.Task;
        });
        Navigation.NavigateTo("/trips/new");
        var cut = Render<CreateTrip>();

        await cut.Find("button[type='button']").ClickAsync();
        await cut.Find("input[type='text']").ChangeAsync("Odeon");
        var submitTask = cut.Find("form").SubmitAsync();

        Assert.True(cut.Find("button[type='submit']").HasAttribute("disabled"));

        await cut.Find("form").SubmitAsync();
        Assert.Equal(1, requestCount);

        tcs.SetResult(new HttpResponseMessage(HttpStatusCode.InternalServerError));
        await submitTask;

        Assert.False(cut.Find("button[type='submit']").HasAttribute("disabled"));
    }

    private void RegisterDefaultMovieList(Guid movieId, string title = "Dune: Part Two")
    {
        var json = $$"""
            {
                "items": [{
                    "id": "{{movieId}}",
                    "title": "{{title}}",
                    "posterUrl": null,
                    "releaseDateUk": "2024-03-01",
                    "tmdbVoteAverage": 8.3,
                    "tmdbVoteCount": 5200,
                    "isNowPlayingUk": true
                }],
                "hasMore": false,
                "nextCursor": null
            }
            """;
        RegisterMovieService((_, _) => JsonResponse(HttpStatusCode.OK, json));
    }

    private StubHttpMessageHandler RegisterMovieService(
        Func<HttpRequestMessage, CancellationToken, HttpResponseMessage> responder)
    {
        var handler = new StubHttpMessageHandler((req, ct) => Task.FromResult(responder(req, ct)));
        var client = new HttpClient(handler) { BaseAddress = TestBaseUri };
        Services.AddSingleton(new MovieService(client));
        return handler;
    }

    private StubHttpMessageHandler RegisterTripService(
        Func<HttpRequestMessage, CancellationToken, HttpResponseMessage> responder) =>
        RegisterTripHandler((req, ct) => Task.FromResult(responder(req, ct)));

    private StubHttpMessageHandler RegisterTripHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
    {
        var handler = new StubHttpMessageHandler(responder);
        var client = new HttpClient(handler) { BaseAddress = TestBaseUri };
        Services.AddSingleton(new TripService(client));
        return handler;
    }

    private static string MovieDetailsJson(Guid movieId, string title) => $$"""
        {
            "id": "{{movieId}}",
            "title": "{{title}}",
            "overview": "Overview text.",
            "posterUrl": null,
            "releaseDateUk": "2025-04-18",
            "runtimeMinutes": 137,
            "tmdbVoteAverage": 8.1,
            "tmdbVoteCount": 1200,
            "isNowPlayingUk": true
        }
        """;

    private static string TripJson(Guid tripId, Guid movieId) => $$"""
        {
            "id": "{{tripId}}",
            "movieId": "{{movieId}}",
            "title": "Dune: Part Two",
            "posterUrl": null,
            "watchedAt": "2026-12-20T20:15:00Z",
            "cinemaName": "BFI IMAX",
            "format": "Imax",
            "pricePaid": 22.50,
            "notes": "Great sound!"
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
