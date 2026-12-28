using System.Net;
using System.Net.Http.Json;
using Cinema.Api.Data;
using Cinema.Api.DTOs;
using Cinema.Api.DTOs.Validators;
using Cinema.Api.Repositories;
using Cinema.Api.Settings;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Moq;

namespace Cinema.Api.Tests.IntegrationTests.ControllerTests;

public sealed class MovieControllerTests(PostgresFixture fixture, CinemaApiFactory factory)
    : IClassFixture<CinemaApiFactory>
{
    private const string MoviesUrl = "/api/movies";

    [Fact]
    public async Task GetMovies_ShouldReturn200WithMoviesInOrder_WhenMoviesExist()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var isolatedDb = await fixture.CreateIsolatedDatabase(ct);
        var dune = TestData.NewMovie(
            title: "Dune",
            posterPath: "/dune.jpg",
            releaseDateUk: new DateOnly(2021, 10, 21),
            tmdbVoteAverage: 7.8M,
            tmdbVoteCount: 11200,
            isNowPlayingUk: true);
        var alien = TestData.NewMovie(
            title: "Alien",
            posterPath: null,
            releaseDateUk: null,
            tmdbVoteAverage: null,
            tmdbVoteCount: null,
            isNowPlayingUk: false);
        await isolatedDb.Seed(movies: [dune, alien]);
        await using var isolatedFactory = CreateIsolatedFactory(isolatedDb);
        var posterBaseUrl = isolatedFactory.Services.GetRequiredService<IOptions<TmdbSettings>>().Value.PosterBaseUrl;
        using var client = isolatedFactory.CreateClient();

        using var response = await client.GetAsync(MoviesUrl, ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var page = await response.Content.ReadFromJsonAsync<PagedResponse<MovieSummaryResponse>>(ct);

        Assert.NotNull(page);
        Assert.False(page.HasMore);
        Assert.Null(page.NextCursor);
        Assert.Equal(
            [
                new MovieSummaryResponse(
                    alien.Id,
                    alien.Title,
                    null,
                    null,
                    null,
                    null,
                    false),
                new MovieSummaryResponse(
                    dune.Id,
                    dune.Title,
                    $"{posterBaseUrl}{dune.PosterPath}",
                    dune.ReleaseDateUk,
                    dune.TmdbVoteAverage,
                    dune.TmdbVoteCount,
                    dune.IsNowPlayingUk)
            ],
            page.Items);
    }

    [Fact]
    public async Task GetMovies_ShouldWalkAllPagesInOrder_WhenPaginatingWithCursor()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var isolatedDb = await fixture.CreateIsolatedDatabase(ct);
        var alien = TestData.NewMovie("Alien", releaseDateUk: new DateOnly(1979, 9, 6));
        var batman = TestData.NewMovie("Batman", releaseDateUk: new DateOnly(1989, 8, 11));
        var casablanca = TestData.NewMovie("Casablanca", releaseDateUk: new DateOnly(1943, 1, 14));
        var dune = TestData.NewMovie("Dune", releaseDateUk: new DateOnly(2021, 10, 21));
        var exMachina = TestData.NewMovie("Ex Machina", releaseDateUk: new DateOnly(2015, 1, 21));
        await isolatedDb.Seed(movies: [dune, alien, exMachina, batman, casablanca]);
        await using var isolatedFactory = CreateIsolatedFactory(isolatedDb);
        using var client = isolatedFactory.CreateClient();

        using var firstResponse = await client.GetAsync($"{MoviesUrl}?limit=2", ct);
        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
        var firstPage = await firstResponse.Content.ReadFromJsonAsync<PagedResponse<MovieSummaryResponse>>(
            ct);

        Assert.NotNull(firstPage);
        Assert.Equal([alien.Id, batman.Id], firstPage.Items.Select(m => m.Id));
        Assert.True(firstPage.HasMore);
        Assert.NotNull(firstPage.NextCursor);

        using var secondResponse = await client.GetAsync($"{MoviesUrl}?limit=2&cursor={firstPage.NextCursor}", ct);
        Assert.Equal(HttpStatusCode.OK, secondResponse.StatusCode);
        var secondPage = await secondResponse.Content.ReadFromJsonAsync<PagedResponse<MovieSummaryResponse>>(
            ct);

        Assert.NotNull(secondPage);
        Assert.Equal([casablanca.Id, dune.Id], secondPage.Items.Select(m => m.Id));
        Assert.True(secondPage.HasMore);
        Assert.NotNull(secondPage.NextCursor);

        using var thirdResponse = await client.GetAsync($"{MoviesUrl}?limit=2&cursor={secondPage.NextCursor}", ct);
        Assert.Equal(HttpStatusCode.OK, thirdResponse.StatusCode);
        var thirdPage = await thirdResponse.Content.ReadFromJsonAsync<PagedResponse<MovieSummaryResponse>>(
            ct);

        Assert.NotNull(thirdPage);
        Assert.Equal([exMachina.Id], thirdPage.Items.Select(m => m.Id));
        Assert.False(thirdPage.HasMore);
        Assert.Null(thirdPage.NextCursor);
    }

    [Fact]
    public async Task GetMovies_ShouldReturn200WithMatchingMovies_WhenSearchIsProvided()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var isolatedDb = await fixture.CreateIsolatedDatabase(ct);
        var darkWaters = TestData.NewMovie("Dark Waters");
        var dune = TestData.NewMovie("Dune");
        var theDarkKnight = TestData.NewMovie("The Dark Knight");
        await isolatedDb.Seed(movies: [theDarkKnight, dune, darkWaters]);
        await using var isolatedFactory = CreateIsolatedFactory(isolatedDb);
        using var client = isolatedFactory.CreateClient();

        using var response = await client.GetAsync($"{MoviesUrl}?search=%20dark%20", ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var page = await response.Content.ReadFromJsonAsync<PagedResponse<MovieSummaryResponse>>(ct);

        Assert.NotNull(page);
        Assert.Equal([darkWaters.Id, theDarkKnight.Id], page.Items.Select(m => m.Id));
        Assert.False(page.HasMore);
        Assert.Null(page.NextCursor);
    }

    [Fact]
    public async Task GetMovies_ShouldReturn200WithEmptyList_WhenNoMoviesExist()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var isolatedDb = await fixture.CreateIsolatedDatabase(ct);
        await using var isolatedFactory = CreateIsolatedFactory(isolatedDb);
        using var client = isolatedFactory.CreateClient();

        using var response = await client.GetAsync(MoviesUrl, ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var page = await response.Content.ReadFromJsonAsync<PagedResponse<MovieSummaryResponse>>(ct);

        Assert.NotNull(page);
        Assert.Empty(page.Items);
        Assert.False(page.HasMore);
        Assert.Null(page.NextCursor);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(MoviesRequestValidator.MaxLimit + 1)]
    public async Task GetMovies_ShouldReturn400ValidationProblem_WhenLimitIsOutOfBounds(int limit)
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = factory.CreateClient();

        using var response = await client.GetAsync($"{MoviesUrl}?limit={limit}", ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(ct);

        Assert.NotNull(problem);
        Assert.Equal(400, problem.Status);
        Assert.Contains(nameof(MoviesRequest.Limit), problem.Errors.Keys);
    }

    [Fact]
    public async Task GetMovies_ShouldReturn400ValidationProblem_WhenCursorIsInvalid()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = factory.CreateClient();

        using var response = await client.GetAsync($"{MoviesUrl}?cursor=not-a-valid-cursor", ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(ct);

        Assert.NotNull(problem);
        Assert.Equal(400, problem.Status);
        Assert.Contains(nameof(MoviesRequest.Cursor), problem.Errors.Keys);
    }

    [Fact]
    public async Task GetMovies_ShouldReturn400ValidationProblem_WhenSearchExceedsMaxLength()
    {
        var ct = TestContext.Current.CancellationToken;
        var tooLongSearch = new string('a', MoviesRequestValidator.MaxSearchLength + 1);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync($"{MoviesUrl}?search={tooLongSearch}", ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(ct);

        Assert.NotNull(problem);
        Assert.Equal(400, problem.Status);
        Assert.Contains(nameof(MoviesRequest.Search), problem.Errors.Keys);
    }

    private WebApplicationFactory<Program> CreateIsolatedFactory(IsolatedPostgresDatabase isolatedDb) =>
        factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.RemoveAll<DbContextOptions<CinemaDbContext>>();
            s.RemoveAll<IDbContextOptionsConfiguration<CinemaDbContext>>();
            s.AddDbContext<CinemaDbContext>(options => options.UseNpgsql(isolatedDb.ConnectionString));
        }));
}
