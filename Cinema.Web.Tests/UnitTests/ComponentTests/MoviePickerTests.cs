using System.Net;
using System.Text;
using Bunit;
using Cinema.Web.Components.Shared;
using Cinema.Web.DTOs;
using Cinema.Web.Services;
using Cinema.Web.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;

namespace Cinema.Web.Tests.UnitTests.ComponentTests;

public sealed class MoviePickerTests : BunitContext
{
    private static readonly Uri TestBaseUri = new("https://test.local/");

    public MoviePickerTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void MoviePicker_ShouldFetchFirst20Movies_OnInitialLoad()
    {
        var duneId = Guid.NewGuid();
        var sinnersId = Guid.NewGuid();
        var requestCount = 0;
        var handler = RegisterMovieService((_, _) =>
        {
            requestCount++;
            return JsonResponse(HttpStatusCode.OK, PagedMoviesJson([
                MovieSummaryJson(duneId, "Dune: Part Two"),
                MovieSummaryJson(sinnersId, "Sinners")
            ], hasMore: true, nextCursor: "cursor-1"));
        });

        var cut = Render<MoviePicker>();

        Assert.Equal(1, requestCount);
        Assert.Equal(HttpMethod.Get, handler.LastRequest?.Method);
        Assert.Equal("/api/movies?limit=20", handler.LastRequest?.RequestUri?.PathAndQuery);
        var buttons = cut.FindAll("button[type='button']");
        Assert.Equal(2, buttons.Count);
        Assert.Contains("Dune: Part Two", buttons[0].TextContent);
        Assert.Contains("Sinners", buttons[1].TextContent);
    }

    [Fact]
    public async Task MoviePicker_ShouldDebounceSearchAndReplaceResults_WhenSearchTextChanges()
    {
        var requestedUrls = new List<string>();
        var duneId = Guid.NewGuid();
        var oppenheimerId = Guid.NewGuid();
        RegisterMovieService((req, _) =>
        {
            var pathAndQuery = req.RequestUri!.PathAndQuery;
            requestedUrls.Add(pathAndQuery);

            var json = pathAndQuery.Contains("search=Oppenheimer")
                ? PagedMoviesJson([MovieSummaryJson(oppenheimerId, "Oppenheimer")], hasMore: false, nextCursor: null)
                : PagedMoviesJson([MovieSummaryJson(duneId, "Dune: Part Two")], hasMore: false, nextCursor: null);

            return JsonResponse(HttpStatusCode.OK, json);
        });
        var cut = Render<MoviePicker>(p => p.Add(c => c.SearchDebounceMs, 50));

        var searchInput = cut.Find("input[type='search']");
        var first = searchInput.InputAsync("O");
        var second = searchInput.InputAsync("Op");
        var third = searchInput.InputAsync("Oppenheimer");
        await Task.WhenAll(first, second, third);

        await cut.WaitForAssertionAsync(() =>
        {
            Assert.Equal(2, requestedUrls.Count);
            Assert.Equal("/api/movies?limit=20&search=Oppenheimer", requestedUrls[1]);
            var item = Assert.Single(cut.FindAll("button[type='button']"));
            Assert.Contains("Oppenheimer", item.TextContent);
        }, timeout: TimeSpan.FromSeconds(2));
    }

    [Fact]
    public async Task MoviePicker_ShouldInvokeOnMovieSelected_WhenMovieClicked()
    {
        var duneId = Guid.NewGuid();
        var sinnersId = Guid.NewGuid();
        MovieSummaryResponse? selected = null;
        RegisterMovieService((_, _) => JsonResponse(HttpStatusCode.OK, PagedMoviesJson([
            MovieSummaryJson(duneId, "Dune: Part Two"),
            MovieSummaryJson(sinnersId, "Sinners")
        ], hasMore: false, nextCursor: null)));
        var cut = Render<MoviePicker>(p => p
            .Add(c => c.OnMovieSelected, movie => selected = movie));

        await cut.FindAll("button[type='button']")[1].ClickAsync();

        Assert.NotNull(selected);
        Assert.Equal(sinnersId, selected.Id);
        Assert.Equal("Sinners", selected.Title);
    }

    [Fact]
    public async Task MoviePicker_ShouldAppendNextPageUsingCursor_WhenLoadMoreCalled()
    {
        var requestedUrls = new List<string>();
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        RegisterMovieService((req, _) =>
        {
            var pathAndQuery = req.RequestUri!.PathAndQuery;
            requestedUrls.Add(pathAndQuery);

            var json = pathAndQuery.Contains("cursor=page-2")
                ? PagedMoviesJson([MovieSummaryJson(secondId, "Sinners")], hasMore: false, nextCursor: null)
                : PagedMoviesJson([MovieSummaryJson(firstId, "Dune: Part Two")], hasMore: true, nextCursor: "page-2");

            return JsonResponse(HttpStatusCode.OK, json);
        });
        var cut = Render<MoviePicker>(p => p.Add(c => c.SearchDebounceMs, 50));

        await cut.Find("input[type='search']").InputAsync("Dune");
        await cut.WaitForAssertionAsync(() =>
            Assert.Contains("/api/movies?limit=20&search=Dune", requestedUrls),
            timeout: TimeSpan.FromSeconds(2));

        await cut.InvokeAsync(() => cut.Instance.LoadMore());

        Assert.Equal("/api/movies?limit=20&cursor=page-2&search=Dune", requestedUrls[^1]);
        var buttons = cut.FindAll("button[type='button']");
        Assert.Equal(2, buttons.Count);
        Assert.Contains("Dune: Part Two", buttons[0].TextContent);
        Assert.Contains("Sinners", buttons[1].TextContent);
    }

    [Fact]
    public async Task MoviePicker_ShouldNotCallApi_WhenLoadMoreCalledWithNoMorePages()
    {
        var requestCount = 0;
        RegisterMovieService((_, _) =>
        {
            requestCount++;
            return JsonResponse(HttpStatusCode.OK, PagedMoviesJson([
                MovieSummaryJson(Guid.NewGuid(), "Dune: Part Two")
            ], hasMore: false, nextCursor: null));
        });
        var cut = Render<MoviePicker>();

        await cut.InvokeAsync(() => cut.Instance.LoadMore());

        Assert.Equal(1, requestCount);
    }

    [Fact]
    public async Task MoviePicker_ShouldNotCallApi_WhenLoadMoreCalledWhileRequestInFlight()
    {
        var requestCount = 0;
        var secondPageTcs = new TaskCompletionSource<HttpResponseMessage>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        RegisterMovieHandler((_, _) =>
        {
            requestCount++;
            return requestCount == 1
                ? Task.FromResult(JsonResponse(HttpStatusCode.OK, PagedMoviesJson([
                    MovieSummaryJson(Guid.NewGuid(), "Dune: Part Two")
                ], hasMore: true, nextCursor: "page-2")))
                : secondPageTcs.Task;
        });
        var cut = Render<MoviePicker>();

        var firstLoadMore = cut.InvokeAsync(() => cut.Instance.LoadMore());
        await cut.InvokeAsync(() => cut.Instance.LoadMore());

        Assert.Equal(2, requestCount);

        secondPageTcs.SetResult(JsonResponse(HttpStatusCode.OK, PagedMoviesJson([
            MovieSummaryJson(Guid.NewGuid(), "Sinners")
        ], hasMore: false, nextCursor: null)));
        await firstLoadMore;
    }

    [Fact]
    public void MoviePicker_ShouldDisplayErrorMessage_WhenApiFails()
    {
        RegisterMovieService((_, _) => new HttpResponseMessage(HttpStatusCode.InternalServerError));

        var cut = Render<MoviePicker>();
        var alert = cut.Find("[role='alert']");

        Assert.False(string.IsNullOrWhiteSpace(alert.TextContent));
        Assert.Empty(cut.FindAll("button[type='button']"));
    }

    private StubHttpMessageHandler RegisterMovieService(
        Func<HttpRequestMessage, CancellationToken, HttpResponseMessage> responder) =>
        RegisterMovieHandler((req, ct) => Task.FromResult(responder(req, ct)));

    private StubHttpMessageHandler RegisterMovieHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
    {
        var handler = new StubHttpMessageHandler(responder);
        var client = new HttpClient(handler) { BaseAddress = TestBaseUri };
        Services.AddSingleton(new MovieService(client));
        return handler;
    }

    private static string PagedMoviesJson(string[] items, bool hasMore, string? nextCursor) => $$"""
        {
            "items": [{{string.Join(",", items)}}],
            "hasMore": {{(hasMore ? "true" : "false")}},
            "nextCursor": {{(nextCursor is null ? "null" : $"\"{nextCursor}\"")}}
        }
        """;

    private static string MovieSummaryJson(Guid movieId, string title) => $$"""
        {
            "id": "{{movieId}}",
            "title": "{{title}}",
            "posterUrl": null,
            "releaseDateUk": "2024-03-01",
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
}
