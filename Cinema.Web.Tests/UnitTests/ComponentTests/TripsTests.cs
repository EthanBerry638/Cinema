using System.Net;
using System.Text;
using AngleSharp.Dom;
using Bunit;
using Cinema.Web.Components.Pages;
using Cinema.Web.Models;
using Cinema.Web.Services;
using Cinema.Web.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;

namespace Cinema.Web.Tests.UnitTests.ComponentTests;

public sealed class TripsTests : BunitContext
{
    private static readonly Uri TestBaseUri = new("https://test.local/");

    public TripsTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void Trips_ShouldRenderLinkToCreateTrip()
    {
        RegisterTripService((_, _) => JsonResponse(HttpStatusCode.OK, PagedTripsJson([], hasMore: false, nextCursor: null)));

        var cut = Render<Trips>();
        var createLink = cut.Find("a[href='/trips/new']");

        Assert.False(string.IsNullOrWhiteSpace(createLink.TextContent));
    }

    [Fact]
    public void Trips_ShouldFetchFirst20TripsAndRenderCards_OnInitialLoad()
    {
        var duneTripId = Guid.NewGuid();
        var sinnersTripId = Guid.NewGuid();
        var requestCount = 0;
        var handler = RegisterTripService((_, _) =>
        {
            requestCount++;
            return JsonResponse(HttpStatusCode.OK, PagedTripsJson([
                TripJson(duneTripId, "Dune: Part Two", "BFI IMAX", Format.Imax, 22.50M),
                TripJson(sinnersTripId, "Sinners", "Odeon Luxe", Format.Dolby, null)
            ], hasMore: true, nextCursor: "cursor-1"));
        });

        var cut = Render<Trips>();

        Assert.Equal(1, requestCount);
        Assert.Equal(HttpMethod.Get, handler.LastRequest?.Method);
        Assert.Equal("/api/me/trips?limit=20", handler.LastRequest?.RequestUri?.PathAndQuery);
        var cards = cut.FindAll("article");
        Assert.Equal(2, cards.Count);
        Assert.Contains("Dune: Part Two", cards[0].TextContent);
        Assert.Contains("BFI IMAX", cards[0].TextContent);
        Assert.Contains("Sinners", cards[1].TextContent);
        Assert.NotNull(cards[0].QuerySelector($"a[href='/trips/{duneTripId}']"));
        Assert.NotNull(cards[1].QuerySelector($"a[href='/trips/{sinnersTripId}']"));
    }

    [Fact]
    public void Trips_ShouldRenderEmptyState_WhenUserHasNoTrips()
    {
        RegisterTripService((_, _) => JsonResponse(HttpStatusCode.OK, PagedTripsJson([], hasMore: false, nextCursor: null)));

        var cut = Render<Trips>();

        Assert.Empty(cut.FindAll("article"));
        Assert.Empty(cut.FindAll("[role='alert']"));
        Assert.NotNull(cut.Find("a[href='/trips/new']"));
    }

    [Fact]
    public void Trips_ShouldDisplayErrorMessage_WhenInitialLoadFails()
    {
        RegisterTripService((_, _) => new HttpResponseMessage(HttpStatusCode.InternalServerError));

        var cut = Render<Trips>();
        var alert = cut.Find("[role='alert']");

        Assert.False(string.IsNullOrWhiteSpace(alert.TextContent));
        Assert.Empty(cut.FindAll("article"));
    }

    [Fact]
    public async Task Trips_ShouldAppendNextPageUsingCursor_WhenLoadMoreCalled()
    {
        var requestedUrls = new List<string>();
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        RegisterTripService((req, _) =>
        {
            var pathAndQuery = req.RequestUri!.PathAndQuery;
            requestedUrls.Add(pathAndQuery);

            var json = pathAndQuery.Contains("cursor=page-2")
                ? PagedTripsJson([TripJson(secondId, "Sinners")], hasMore: false, nextCursor: null)
                : PagedTripsJson([TripJson(firstId, "Dune: Part Two")], hasMore: true, nextCursor: "page-2");

            return JsonResponse(HttpStatusCode.OK, json);
        });
        var cut = Render<Trips>();

        await cut.InvokeAsync(() => cut.Instance.LoadMore());

        Assert.Equal("/api/me/trips?limit=20&cursor=page-2", requestedUrls[^1]);
        var cards = cut.FindAll("article");
        Assert.Equal(2, cards.Count);
        Assert.Contains("Dune: Part Two", cards[0].TextContent);
        Assert.Contains("Sinners", cards[1].TextContent);
    }

    [Fact]
    public async Task Trips_ShouldNotCallApi_WhenLoadMoreCalledWithNoMorePages()
    {
        var requestCount = 0;
        RegisterTripService((_, _) =>
        {
            requestCount++;
            return JsonResponse(HttpStatusCode.OK, PagedTripsJson([
                TripJson(Guid.NewGuid(), "Dune: Part Two")
            ], hasMore: false, nextCursor: null));
        });
        var cut = Render<Trips>();

        await cut.InvokeAsync(() => cut.Instance.LoadMore());

        Assert.Equal(1, requestCount);
    }

    [Fact]
    public async Task Trips_ShouldNotCallApi_WhenLoadMoreCalledWhileRequestInFlight()
    {
        var requestCount = 0;
        var secondPageTcs = new TaskCompletionSource<HttpResponseMessage>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        RegisterTripHandler((_, _) =>
        {
            requestCount++;
            return requestCount == 1
                ? Task.FromResult(JsonResponse(HttpStatusCode.OK, PagedTripsJson([
                    TripJson(Guid.NewGuid(), "Dune: Part Two")
                ], hasMore: true, nextCursor: "page-2")))
                : secondPageTcs.Task;
        });
        var cut = Render<Trips>();

        var firstLoadMore = cut.InvokeAsync(() => cut.Instance.LoadMore());
        await cut.InvokeAsync(() => cut.Instance.LoadMore());

        Assert.Equal(2, requestCount);

        secondPageTcs.SetResult(JsonResponse(HttpStatusCode.OK, PagedTripsJson([
            TripJson(Guid.NewGuid(), "Sinners")
        ], hasMore: false, nextCursor: null)));
        await firstLoadMore;
    }

    [Fact]
    public async Task Trips_ShouldOpenModalAndDeleteTrip_WhenDeleteConfirmed()
    {
        var duneTripId = Guid.NewGuid();
        var sinnersTripId = Guid.NewGuid();
        HttpRequestMessage? deleteRequest = null;
        RegisterTripService((req, _) =>
        {
            if (req.Method == HttpMethod.Delete)
            {
                deleteRequest = req;
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }

            return JsonResponse(HttpStatusCode.OK, PagedTripsJson([
                TripJson(duneTripId, "Dune: Part Two"),
                TripJson(sinnersTripId, "Sinners")
            ], hasMore: false, nextCursor: null));
        });
        var cut = Render<Trips>();

        await cut.FindAll("article")[0].QuerySelector("button[type='button']")!.ClickAsync();
        var dialog = cut.Find("[role='dialog']");
        Assert.Contains("Dune: Part Two", dialog.TextContent);

        await FindDialogButton(cut, "Delete").ClickAsync();

        Assert.NotNull(deleteRequest);
        Assert.Equal(HttpMethod.Delete, deleteRequest.Method);
        Assert.Equal($"/api/trips/{duneTripId}", deleteRequest.RequestUri?.PathAndQuery);
        Assert.Empty(cut.FindAll("[role='dialog']"));
        var remainingCard = Assert.Single(cut.FindAll("article"));
        Assert.Contains("Sinners", remainingCard.TextContent);
    }

    [Fact]
    public async Task Trips_ShouldCloseModalAndNotDeleteTrip_WhenDeleteCancelled()
    {
        var duneTripId = Guid.NewGuid();
        var deleteCalled = false;
        RegisterTripService((req, _) =>
        {
            if (req.Method == HttpMethod.Delete)
            {
                deleteCalled = true;
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }

            return JsonResponse(HttpStatusCode.OK, PagedTripsJson([
                TripJson(duneTripId, "Dune: Part Two")
            ], hasMore: false, nextCursor: null));
        });
        var cut = Render<Trips>();

        await cut.Find("article button[type='button']").ClickAsync();
        Assert.Single(cut.FindAll("[role='dialog']"));

        await FindDialogButton(cut, "Cancel").ClickAsync();

        Assert.False(deleteCalled);
        Assert.Empty(cut.FindAll("[role='dialog']"));
        Assert.Single(cut.FindAll("article"));
    }

    [Fact]
    public async Task Trips_ShouldDisplayErrorAndKeepTrip_WhenDeleteFails()
    {
        var duneTripId = Guid.NewGuid();
        RegisterTripService((req, _) => req.Method == HttpMethod.Delete
            ? new HttpResponseMessage(HttpStatusCode.InternalServerError)
            : JsonResponse(HttpStatusCode.OK, PagedTripsJson([
                TripJson(duneTripId, "Dune: Part Two")
            ], hasMore: false, nextCursor: null)));
        var cut = Render<Trips>();

        await cut.Find("article button[type='button']").ClickAsync();
        await FindDialogButton(cut, "Delete").ClickAsync();

        var alert = cut.Find("[role='alert']");
        Assert.False(string.IsNullOrWhiteSpace(alert.TextContent));
        Assert.Single(cut.FindAll("article"));
    }

    [Fact]
    public async Task Trips_ShouldDisableConfirmButtonAndIgnoreDuplicateClicks_WhileDeleteInFlight()
    {
        var duneTripId = Guid.NewGuid();
        var deleteCount = 0;
        var deleteTcs = new TaskCompletionSource<HttpResponseMessage>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        RegisterTripHandler((req, _) =>
        {
            if (req.Method == HttpMethod.Delete)
            {
                deleteCount++;
                return deleteTcs.Task;
            }

            return Task.FromResult(JsonResponse(HttpStatusCode.OK, PagedTripsJson([
                TripJson(duneTripId, "Dune: Part Two")
            ], hasMore: false, nextCursor: null)));
        });
        var cut = Render<Trips>();

        await cut.Find("article button[type='button']").ClickAsync();
        var confirmButton = FindDialogButton(cut, "Delete");
        var deleteTask = confirmButton.ClickAsync();

        Assert.True(FindDialogButton(cut, "Delete").HasAttribute("disabled"));

        await FindDialogButton(cut, "Delete").ClickAsync();
        Assert.Equal(1, deleteCount);

        deleteTcs.SetResult(new HttpResponseMessage(HttpStatusCode.NoContent));
        await deleteTask;

        Assert.Empty(cut.FindAll("[role='dialog']"));
        Assert.Empty(cut.FindAll("article"));
    }

    private static IElement FindDialogButton(IRenderedComponent<Trips> cut, string text) =>
        cut.FindAll("[role='dialog'] button[type='button']")
            .Single(b => b.TextContent.Contains(text, StringComparison.OrdinalIgnoreCase));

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

    private static string PagedTripsJson(string[] items, bool hasMore, string? nextCursor) => $$"""
        {
            "items": [{{string.Join(",", items)}}],
            "hasMore": {{(hasMore ? "true" : "false")}},
            "nextCursor": {{(nextCursor is null ? "null" : $"\"{nextCursor}\"")}}
        }
        """;

    private static string TripJson(
        Guid tripId,
        string title,
        string cinemaName = "Odeon",
        Format format = Format.Standard,
        decimal? pricePaid = null) => $$"""
        {
            "id": "{{tripId}}",
            "movieId": "{{Guid.NewGuid()}}",
            "title": "{{title}}",
            "posterUrl": null,
            "watchedAt": "2026-12-12T19:30:00Z",
            "cinemaName": "{{cinemaName}}",
            "format": "{{format}}",
            "pricePaid": {{(pricePaid is null ? "null" : pricePaid.Value.ToString(System.Globalization.CultureInfo.InvariantCulture))}},
            "notes": null
        }
        """;

    private static HttpResponseMessage JsonResponse(HttpStatusCode statusCode, string json) =>
        new(statusCode)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
}
