using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Cinema.Api.DTOs;
using Cinema.Api.DTOs.Validators;
using Cinema.Api.Models;
using Cinema.Api.Repositories;
using Cinema.Api.Settings;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Moq;

namespace Cinema.Api.Tests.IntegrationTests.ControllerTests;

public sealed class TripControllerTests(PostgresFixture fixture, CinemaApiFactory factory)
    : IClassFixture<CinemaApiFactory>
{
    private const string MyTripsUrl = "/api/me/trips";
    private const string TripsUrl = "/api/trips";
    private const int TestRateLimit = 3;

    public static TheoryData<string, string> TripEndpoints =>
    [
        ("GET", MyTripsUrl),
        ("GET", $"{TripsUrl}/11111111-1111-1111-1111-111111111111"),
        ("PUT", $"{TripsUrl}/11111111-1111-1111-1111-111111111111"),
        ("POST", TripsUrl),
        ("DELETE", $"{TripsUrl}/11111111-1111-1111-1111-111111111111")
    ];

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    [Fact]
    public async Task MyTrips_ShouldReturn200WithTripsNewestFirst_WhenUserHasTrips()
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

        using var client = CreateClientFor(user.Id);

        using var response = await client.GetAsync(MyTripsUrl, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var page = await response.Content.ReadFromJsonAsync<PagedResponse<TripSummaryResponse>>(
            JsonOptions, TestContext.Current.CancellationToken);

        Assert.NotNull(page);
        Assert.Equal([newerTrip.Id, olderTrip.Id], page.Items.Select(t => t.Id));
    }

    [Fact]
    public async Task MyTrips_ShouldReturn200WithEmptyList_WhenUserHasNoTrips()
    {
        var user = TestData.NewUser();
        var otherUser = TestData.NewUser();
        var movie = TestData.NewMovie("Test Movie Title");
        await fixture.Seed(
            users: [user, otherUser],
            movies: [movie],
            trips: [TestData.NewTrip(otherUser.Id, movie.Id, DateTime.UtcNow)]);

        using var client = CreateClientFor(user.Id);

        using var response = await client.GetAsync(MyTripsUrl, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var page = await response.Content.ReadFromJsonAsync<PagedResponse<TripSummaryResponse>>(
            JsonOptions, TestContext.Current.CancellationToken);

        Assert.NotNull(page);
        Assert.Empty(page.Items);
        Assert.False(page.HasMore);
        Assert.Null(page.NextCursor);
    }

    [Fact]
    public async Task MyTrips_ShouldIsolateRateLimitPerUser()
    {
        await using var rateLimitedFactory = CreateRateLimitedFactory();
        using var greedy = CreateClientFor(Guid.NewGuid(), rateLimitedFactory);
        using var other = CreateClientFor(Guid.NewGuid(), rateLimitedFactory);

        for (var i = 0; i < TestRateLimit; i++)
        {
            using var _ = await greedy.GetAsync(MyTripsUrl, TestContext.Current.CancellationToken);
        }

        using var greedyLimited = await greedy.GetAsync(MyTripsUrl, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.TooManyRequests, greedyLimited.StatusCode);

        using var response = await other.GetAsync(MyTripsUrl, TestContext.Current.CancellationToken);
        Assert.NotEqual(HttpStatusCode.TooManyRequests, response.StatusCode);
    }

    [Fact]
    public async Task MyTrips_ShouldSerializeFormatAsString()
    {
        var user = TestData.NewUser();
        var movie = TestData.NewMovie("Movie");
        var trip = TestData.NewTrip(user.Id, movie.Id, DateTime.UtcNow.AddDays(-7), Format.Dolby);
        await fixture.Seed(users: [user], movies: [movie], trips: [trip]);

        using var client = CreateClientFor(user.Id);

        using var response = await client.GetAsync(MyTripsUrl, TestContext.Current.CancellationToken);
        var json = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        var node = json!["items"]![0]!["format"];

        Assert.Equal(JsonValueKind.String, node!.GetValueKind());
        Assert.Equal("Dolby", node.GetValue<string>());
    }

    [Fact]
    public async Task MyTrips_ShouldReturn500ProblemDetails_WhenUnhandledExceptionThrown()
    {
        var throwingRepo = new Mock<ITripRepository>();
        throwingRepo.Setup(r => r.MyTrips(
                It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<TripCursor?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception());
        await using var throwingFactory = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
            s.RemoveAll<ITripRepository>().AddScoped(_ => throwingRepo.Object)));
        using var client = CreateClientFor(Guid.NewGuid(), throwingFactory);

        using var response = await client.GetAsync(MyTripsUrl, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken);

        Assert.NotNull(problem);
        Assert.Equal(500, problem.Status);
        Assert.False(string.IsNullOrWhiteSpace(problem.Title));
    }

    [Fact]
    public async Task MyTrips_ShouldNotLeakExceptionMessage_WhenUnhandledExceptionThrown()
    {
        var exceptionMessage = "a very specific exception message";
        var throwingRepo = new Mock<ITripRepository>();
        throwingRepo.Setup(r => r.MyTrips(
                It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<TripCursor?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception(exceptionMessage));
        await using var throwingFactory = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
            s.RemoveAll<ITripRepository>().AddScoped(_ => throwingRepo.Object)));
        using var client = CreateClientFor(Guid.NewGuid(), throwingFactory);

        using var response = await client.GetAsync(MyTripsUrl, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.DoesNotContain(exceptionMessage, body);
    }

    [Fact]
    public async Task MyTrips_ShouldWalkAllPagesInOrder_WhenPaginatingWithCursor()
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
            trips: [trip3, trip1, trip5, trip2, trip4]);

        using var client = CreateClientFor(user.Id);

        using var firstResponse = await client.GetAsync($"{MyTripsUrl}?limit=2", ct);
        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
        var firstPage = await firstResponse.Content.ReadFromJsonAsync<PagedResponse<TripSummaryResponse>>(
            JsonOptions, ct);

        Assert.NotNull(firstPage);
        Assert.Equal([trip1.Id, trip2.Id], firstPage.Items.Select(t => t.Id));
        Assert.True(firstPage.HasMore);
        Assert.NotNull(firstPage.NextCursor);

        using var secondResponse = await client.GetAsync($"{MyTripsUrl}?limit=2&cursor={firstPage.NextCursor}", ct);
        Assert.Equal(HttpStatusCode.OK, secondResponse.StatusCode);
        var secondPage = await secondResponse.Content.ReadFromJsonAsync<PagedResponse<TripSummaryResponse>>(
            JsonOptions, ct);

        Assert.NotNull(secondPage);
        Assert.Equal([trip3.Id, trip4.Id], secondPage.Items.Select(t => t.Id));
        Assert.True(secondPage.HasMore);
        Assert.NotNull(secondPage.NextCursor);

        using var thirdResponse = await client.GetAsync($"{MyTripsUrl}?limit=2&cursor={secondPage.NextCursor}", ct);
        Assert.Equal(HttpStatusCode.OK, thirdResponse.StatusCode);
        var thirdPage = await thirdResponse.Content.ReadFromJsonAsync<PagedResponse<TripSummaryResponse>>(
            JsonOptions, ct);

        Assert.NotNull(thirdPage);
        Assert.Equal([trip5.Id], thirdPage.Items.Select(t => t.Id));
        Assert.False(thirdPage.HasMore);
        Assert.Null(thirdPage.NextCursor);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(MyTripsRequestValidator.MaxLimit + 1)]
    public async Task MyTrips_ShouldReturn400ValidationProblem_WhenLimitIsOutOfBounds(int limit)
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = CreateClientFor(Guid.NewGuid());

        using var response = await client.GetAsync($"{MyTripsUrl}?limit={limit}", ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(ct);

        Assert.NotNull(problem);
        Assert.Equal(400, problem.Status);
        Assert.Contains(nameof(MyTripsRequest.Limit), problem.Errors.Keys);
    }

    [Fact]
    public async Task MyTrips_ShouldReturn400ValidationProblem_WhenCursorIsInvalid()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = CreateClientFor(Guid.NewGuid());

        using var response = await client.GetAsync($"{MyTripsUrl}?cursor=not-a-valid-cursor", ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(ct);

        Assert.NotNull(problem);
        Assert.Equal(400, problem.Status);
        Assert.Contains(nameof(MyTripsRequest.Cursor), problem.Errors.Keys);
    }

    [Fact]
    public async Task GetTrip_ShouldReturn200WithTrip_WhenTripExistsForUser()
    {
        var ct = TestContext.Current.CancellationToken;
        var watchedAt = new DateTime(2026, 12, 12, 19, 30, 0, DateTimeKind.Utc);
        var user = TestData.NewUser();
        var movie = TestData.NewMovie("Dune: Part Two", "/poster.jpg");
        var trip = TestData.NewTrip(
            user.Id,
            movie.Id,
            watchedAt,
            format: Format.Imax,
            pricePaid: 14.50M,
            notes: "Great seats");
        await fixture.Seed(
            users: [user],
            movies: [movie],
            trips: [trip]);
        var posterBaseUrl = factory.Services.GetRequiredService<IOptions<TmdbSettings>>().Value.PosterBaseUrl;

        using var client = CreateClientFor(user.Id);

        using var response = await client.GetAsync($"{TripsUrl}/{trip.Id}", ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<TripSummaryResponse>(JsonOptions, ct);

        Assert.Equal(
            new TripSummaryResponse(
                trip.Id,
                movie.Id,
                movie.Title,
                $"{posterBaseUrl}{movie.PosterPath}",
                watchedAt,
                trip.CinemaName,
                trip.Format,
                trip.PricePaid,
                trip.Notes),
            result);
    }

    [Fact]
    public async Task GetTrip_ShouldReturn404_WhenTripDoesNotExist()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = CreateClientFor(Guid.NewGuid());

        using var response = await client.GetAsync($"{TripsUrl}/{Guid.NewGuid()}", ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetTrip_ShouldReturn404_WhenTripBelongsToAnotherUser()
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

        using var client = CreateClientFor(userWithoutTrip.Id);

        using var response = await client.GetAsync($"{TripsUrl}/{trip.Id}", ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetTrip_ShouldReturn400ValidationProblem_WhenIdIsNotAGuid()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = CreateClientFor(Guid.NewGuid());

        using var response = await client.GetAsync($"{TripsUrl}/not-a-guid", ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(ct);

        Assert.NotNull(problem);
        Assert.Equal(400, problem.Status);
        Assert.Contains("tripId", problem.Errors.Keys);
    }

    [Fact]
    public async Task UpdateTrip_ShouldReturn200WithUpdatedTrip_WhenTripExistsForUser()
    {
        var ct = TestContext.Current.CancellationToken;
        var originalWatchedAt = new DateTime(2026, 12, 10, 19, 30, 0, DateTimeKind.Utc);
        var originalCreatedAt = new DateTime(2026, 12, 10, 20, 0, 0, DateTimeKind.Utc);
        var updatedWatchedAt = new DateTime(2026, 12, 12, 19, 30, 0, DateTimeKind.Utc);
        var user = TestData.NewUser();
        var originalMovie = TestData.NewMovie("Original Movie", "/original.jpg");
        var updatedMovie = TestData.NewMovie("Dune: Part Two", "/poster.jpg");
        var trip = TestData.NewTrip(
            user.Id,
            originalMovie.Id,
            originalWatchedAt,
            format: Format.Standard,
            createdAt: originalCreatedAt,
            pricePaid: 10.00M,
            notes: "Original notes");
        await fixture.Seed(
            users: [user],
            movies: [originalMovie, updatedMovie],
            trips: [trip]);
        var request = new UpdateTripRequest(
            MovieId: updatedMovie.Id,
            CinemaName: "Odeon Leicester Square",
            Format: Format.Imax,
            WatchedAt: updatedWatchedAt,
            PricePaid: 14.50M,
            Notes: "Great seats");
        var posterBaseUrl = factory.Services.GetRequiredService<IOptions<TmdbSettings>>().Value.PosterBaseUrl;

        using var client = CreateClientFor(user.Id);

        using var response = await client.PutAsJsonAsync($"{TripsUrl}/{trip.Id}", request, JsonOptions, ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var updated = await response.Content.ReadFromJsonAsync<TripSummaryResponse>(JsonOptions, ct);

        Assert.Equal(
            new TripSummaryResponse(
                trip.Id,
                updatedMovie.Id,
                updatedMovie.Title,
                $"{posterBaseUrl}{updatedMovie.PosterPath}",
                updatedWatchedAt,
                request.CinemaName,
                request.Format,
                request.PricePaid,
                request.Notes),
            updated);

        await using var verifyDb = fixture.CreateDbContext();
        var saved = await verifyDb.Trips.SingleOrDefaultAsync(t => t.Id == trip.Id, ct);
        Assert.NotNull(saved);
        Assert.Equal(user.Id, saved.UserId);
        Assert.Equal(updatedMovie.Id, saved.MovieId);
        Assert.Equal(updatedWatchedAt, saved.WatchedAt);
        Assert.Equal(request.CinemaName, saved.CinemaName);
        Assert.Equal(request.Format, saved.Format);
        Assert.Equal(request.PricePaid, saved.PricePaid);
        Assert.Equal(request.Notes, saved.Notes);
        Assert.Equal(originalCreatedAt, saved.CreatedAt);
    }

    [Fact]
    public async Task UpdateTrip_ShouldReturn404_WhenTripDoesNotExist()
    {
        var ct = TestContext.Current.CancellationToken;
        var user = TestData.NewUser();
        var movie = TestData.NewMovie("Test Movie");
        await fixture.Seed(
            users: [user],
            movies: [movie]);
        var request = TestData.NewUpdateTripRequest(movieId: movie.Id);

        using var client = CreateClientFor(user.Id);

        using var response = await client.PutAsJsonAsync($"{TripsUrl}/{Guid.NewGuid()}", request, JsonOptions, ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task UpdateTrip_ShouldReturn404_WhenMovieDoesNotExist()
    {
        var ct = TestContext.Current.CancellationToken;
        var user = TestData.NewUser();
        var originalMovie = TestData.NewMovie("Original Movie");
        var trip = TestData.NewTrip(user.Id, originalMovie.Id, new DateTime(2026, 12, 10, 19, 30, 0, DateTimeKind.Utc));
        await fixture.Seed(
            users: [user],
            movies: [originalMovie],
            trips: [trip]);
        var request = TestData.NewUpdateTripRequest();

        using var client = CreateClientFor(user.Id);

        using var response = await client.PutAsJsonAsync($"{TripsUrl}/{trip.Id}", request, JsonOptions, ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await using var verifyDb = fixture.CreateDbContext();
        var saved = await verifyDb.Trips.SingleOrDefaultAsync(t => t.Id == trip.Id, ct);
        Assert.NotNull(saved);
        Assert.Equal(originalMovie.Id, saved.MovieId);
        Assert.Equal(trip.CinemaName, saved.CinemaName);
    }

    [Fact]
    public async Task UpdateTrip_ShouldReturn404AndNotModifyTrip_WhenTripBelongsToAnotherUser()
    {
        var ct = TestContext.Current.CancellationToken;
        var userWithTrip = TestData.NewUser();
        var userWithoutTrip = TestData.NewUser();
        var originalMovie = TestData.NewMovie("Original Movie");
        var updatedMovie = TestData.NewMovie("Updated Movie");
        var trip = TestData.NewTrip(
            userWithTrip.Id,
            originalMovie.Id,
            new DateTime(2026, 12, 10, 19, 30, 0, DateTimeKind.Utc));
        await fixture.Seed(
            users: [userWithTrip, userWithoutTrip],
            movies: [originalMovie, updatedMovie],
            trips: [trip]);
        var request = TestData.NewUpdateTripRequest(movieId: updatedMovie.Id, cinemaName: "Other Cinema");

        using var client = CreateClientFor(userWithoutTrip.Id);

        using var response = await client.PutAsJsonAsync($"{TripsUrl}/{trip.Id}", request, JsonOptions, ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await using var verifyDb = fixture.CreateDbContext();
        var saved = await verifyDb.Trips.SingleOrDefaultAsync(t => t.Id == trip.Id, ct);
        Assert.NotNull(saved);
        Assert.Equal(originalMovie.Id, saved.MovieId);
        Assert.Equal(trip.CinemaName, saved.CinemaName);
    }

    [Fact]
    public async Task UpdateTrip_ShouldReturn400ValidationProblem_WhenRequestIsInvalid()
    {
        var ct = TestContext.Current.CancellationToken;
        var request = TestData.NewUpdateTripRequest() with { PricePaid = -1 };
        using var client = CreateClientFor(Guid.NewGuid());

        using var response = await client.PutAsJsonAsync($"{TripsUrl}/{Guid.NewGuid()}", request, JsonOptions, ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(ct);

        Assert.NotNull(problem);
        Assert.Equal(400, problem.Status);
        Assert.Contains(nameof(UpdateTripRequest.PricePaid), problem.Errors.Keys);
    }

    [Fact]
    public async Task UpdateTrip_ShouldReturn400ValidationProblem_WhenIdIsNotAGuid()
    {
        var ct = TestContext.Current.CancellationToken;
        var request = TestData.NewUpdateTripRequest();
        using var client = CreateClientFor(Guid.NewGuid());

        using var response = await client.PutAsJsonAsync($"{TripsUrl}/not-a-guid", request, JsonOptions, ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(ct);

        Assert.NotNull(problem);
        Assert.Equal(400, problem.Status);
        Assert.Contains("tripId", problem.Errors.Keys);
    }

    [Fact]
    public async Task CreateTrip_ShouldReturn201WithLocationAndPersistTrip_WhenRequestIsValid()
    {
        var ct = TestContext.Current.CancellationToken;
        var watchedAt = new DateTime(2026, 12, 12, 19, 30, 0, DateTimeKind.Utc);
        var user = TestData.NewUser();
        var movie = TestData.NewMovie("Dune: Part Two", "/poster.jpg");
        await fixture.Seed(
            users: [user],
            movies: [movie]);
        var request = new CreateTripRequest(
            MovieId: movie.Id,
            CinemaName: "Odeon Leicester Square",
            Format: Format.Imax,
            WatchedAt: watchedAt,
            PricePaid: 14.50M,
            Notes: "Great seats");
        var posterBaseUrl = factory.Services.GetRequiredService<IOptions<TmdbSettings>>().Value.PosterBaseUrl;

        using var client = CreateClientFor(user.Id);

        using var response = await client.PostAsJsonAsync(TripsUrl, request, JsonOptions, ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = await response.Content.ReadFromJsonAsync<TripSummaryResponse>(JsonOptions, ct);

        Assert.NotNull(created);
        Assert.NotEqual(Guid.Empty, created.Id);
        Assert.Equal(new Uri(client.BaseAddress!, $"{TripsUrl}/{created.Id}"), response.Headers.Location);
        Assert.Equal(
            new TripSummaryResponse(
                created.Id,
                movie.Id,
                movie.Title,
                $"{posterBaseUrl}{movie.PosterPath}",
                watchedAt,
                request.CinemaName,
                request.Format,
                request.PricePaid,
                request.Notes),
            created);

        await using var verifyDb = fixture.CreateDbContext();
        var saved = await verifyDb.Trips.SingleOrDefaultAsync(t => t.Id == created.Id, ct);
        Assert.NotNull(saved);
        Assert.Equal(user.Id, saved.UserId);
        Assert.Equal(movie.Id, saved.MovieId);
    }

    [Fact]
    public async Task CreateTrip_ShouldReturn404_WhenMovieDoesNotExist()
    {
        var ct = TestContext.Current.CancellationToken;
        var user = TestData.NewUser();
        await fixture.Seed(users: [user]);
        var request = TestData.NewCreateTripRequest();

        using var client = CreateClientFor(user.Id);

        using var response = await client.PostAsJsonAsync(TripsUrl, request, JsonOptions, ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await using var verifyDb = fixture.CreateDbContext();
        Assert.False(await verifyDb.Trips.AnyAsync(t => t.UserId == user.Id, ct));
    }

    [Fact]
    public async Task CreateTrip_ShouldReturn400ValidationProblem_WhenRequestIsInvalid()
    {
        var ct = TestContext.Current.CancellationToken;
        var request = TestData.NewCreateTripRequest() with { PricePaid = -1 };
        using var client = CreateClientFor(Guid.NewGuid());

        using var response = await client.PostAsJsonAsync(TripsUrl, request, JsonOptions, ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(ct);

        Assert.NotNull(problem);
        Assert.Equal(400, problem.Status);
        Assert.Contains(nameof(CreateTripRequest.PricePaid), problem.Errors.Keys);
    }

    [Fact]
    public async Task DeleteTrip_ShouldReturn204AndDeleteOnlyTargetTrip_WhenTripExistsForUser()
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

        using var client = CreateClientFor(user1.Id);

        using var response = await client.DeleteAsync($"{TripsUrl}/{tripToDelete.Id}", ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await using var verifyDb = fixture.CreateDbContext();
        Assert.False(await verifyDb.Trips.AnyAsync(t => t.Id == tripToDelete.Id, ct));
        Assert.True(await verifyDb.Trips.AnyAsync(t => t.Id == otherUser1Trip.Id, ct));
        Assert.True(await verifyDb.Trips.AnyAsync(t => t.Id == user2Trip.Id, ct));
    }

    [Fact]
    public async Task DeleteTrip_ShouldReturn404_WhenTripDoesNotExist()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = CreateClientFor(Guid.NewGuid());

        using var response = await client.DeleteAsync($"{TripsUrl}/{Guid.NewGuid()}", ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task DeleteTrip_ShouldReturn404AndNotDeleteTrip_WhenTripBelongsToAnotherUser()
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

        using var client = CreateClientFor(userWithoutTrip.Id);

        using var response = await client.DeleteAsync($"{TripsUrl}/{trip.Id}", ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await using var verifyDb = fixture.CreateDbContext();
        Assert.True(await verifyDb.Trips.AnyAsync(t => t.Id == trip.Id, ct));
    }

    [Fact]
    public async Task DeleteTrip_ShouldReturn400ValidationProblem_WhenIdIsNotAGuid()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = CreateClientFor(Guid.NewGuid());

        using var response = await client.DeleteAsync($"{TripsUrl}/not-a-guid", ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(ct);

        Assert.NotNull(problem);
        Assert.Equal(400, problem.Status);
        Assert.Contains("tripId", problem.Errors.Keys);
    }

    [Theory]
    [MemberData(nameof(TripEndpoints))]
    public async Task TripEndpoints_ShouldReturn401_WhenNotAuthenticated(string method, string path)
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = factory.CreateClient();

        using var response = await Send(client, method, path, ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(TripEndpoints))]
    public async Task TripEndpoints_ShouldReturn401_WhenUserDoesNotHaveAnId(string method, string path)
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.UserIdHeader, "not a guid");

        using var response = await Send(client, method, path, ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(TripEndpoints))]
    public async Task TripEndpoints_ShouldReturn429_WhenRateLimitExceeded(string method, string path)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var rateLimitedFactory = CreateRateLimitedFactory();
        using var client = CreateClientFor(Guid.NewGuid(), rateLimitedFactory);

        for (var i = 0; i < TestRateLimit; i++)
        {
            using var response = await Send(client, method, path, ct);
            Assert.NotEqual(HttpStatusCode.TooManyRequests, response.StatusCode);
        }

        using var limited = await Send(client, method, path, ct);
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
    }

    private HttpClient CreateClientFor(Guid userId, WebApplicationFactory<Program>? customFactory = null)
    {
        var client = (customFactory ?? factory).CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.UserIdHeader, userId.ToString());
        return client;
    }

    private WebApplicationFactory<Program> CreateRateLimitedFactory() =>
        factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
            s.Configure<TripRateLimitSettings>(o => o.PermitLimit = TestRateLimit)));

    private static async Task<HttpResponseMessage> Send(
        HttpClient client,
        string method,
        string path,
        CancellationToken ct)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (method == "POST")
            request.Content = JsonContent.Create(TestData.NewCreateTripRequest(), options: JsonOptions);
        else if (method == "PUT")
            request.Content = JsonContent.Create(TestData.NewUpdateTripRequest(), options: JsonOptions);

        return await client.SendAsync(request, ct);
    }
}
