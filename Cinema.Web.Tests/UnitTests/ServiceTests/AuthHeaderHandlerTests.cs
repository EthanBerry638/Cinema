using System.Net;
using System.Text;
using Cinema.Web.Models;
using Cinema.Web.Services;

namespace Cinema.Web.Tests.UnitTests.ServiceTests;

public sealed class AuthHeaderHandlerTests
{
    private static readonly Uri TestBaseUri = new("https://test.local/");
    private static readonly DateTimeOffset Now = new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task SendAsync_ShouldSendWithoutAuthHeader_WhenNoSessionExists()
    {
        var ct = TestContext.Current.CancellationToken;
        var store = new TokenStore(new FakeAuthSessionStorage());
        var (client, apiHandler, _) = CreateClient(
            store,
            apiResponder: (_, _) => new HttpResponseMessage(HttpStatusCode.Unauthorized),
            authResponder: (_, _) => throw new InvalidOperationException("Refresh should not be called."));

        using var response = await client.GetAsync("api/me/trips", ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(apiHandler.LastRequest?.Headers.Authorization);
    }

    [Fact]
    public async Task SendAsync_ShouldAttachBearerToken_WhenSessionIsValid()
    {
        var ct = TestContext.Current.CancellationToken;
        var store = new TokenStore(new FakeAuthSessionStorage());
        await store.Set(new AuthSession("access-123", "refresh-456", Now.AddMinutes(30), "user@example.com"));
        var (client, apiHandler, _) = CreateClient(
            store,
            apiResponder: (_, _) => new HttpResponseMessage(HttpStatusCode.OK),
            authResponder: (_, _) => throw new InvalidOperationException("Refresh should not be called."));

        using var response = await client.GetAsync("api/me/trips", ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Bearer", apiHandler.LastRequest?.Headers.Authorization?.Scheme);
        Assert.Equal("access-123", apiHandler.LastRequest?.Headers.Authorization?.Parameter);
    }

    [Fact]
    public async Task SendAsync_ShouldRefreshProactivelyAndAttachNewToken_WhenSessionIsExpiringSoon()
    {
        var ct = TestContext.Current.CancellationToken;
        var store = new TokenStore(new FakeAuthSessionStorage());
        await store.Set(new AuthSession("old-access", "old-refresh", Now.AddSeconds(30), "user@example.com"));
        var refreshCalls = 0;
        var (client, apiHandler, _) = CreateClient(
            store,
            apiResponder: (_, _) => new HttpResponseMessage(HttpStatusCode.OK),
            authResponder: (_, _) =>
            {
                refreshCalls++;
                return JsonResponse(HttpStatusCode.OK, TokenJson("new-access", "new-refresh", 3600));
            });

        using var response = await client.GetAsync("api/me/trips", ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, refreshCalls);
        Assert.Equal("new-access", apiHandler.LastRequest?.Headers.Authorization?.Parameter);
        Assert.Equal("new-access", store.Current?.AccessToken);
        Assert.Equal("new-refresh", store.Current?.RefreshToken);
        Assert.Equal(Now.AddSeconds(3600), store.Current?.ExpiresAtUtc);
        Assert.Equal("user@example.com", store.Current?.Email);
    }

    [Fact]
    public async Task SendAsync_ShouldRefreshAndRetryOnce_WhenApiReturns401()
    {
        var ct = TestContext.Current.CancellationToken;
        var store = new TokenStore(new FakeAuthSessionStorage());
        await store.Set(new AuthSession("old-access", "old-refresh", Now.AddMinutes(30), "user@example.com"));
        var apiCalls = 0;
        var (client, apiHandler, _) = CreateClient(
            store,
            apiResponder: (req, _) =>
            {
                apiCalls++;
                return req.Headers.Authorization?.Parameter == "new-access"
                    ? new HttpResponseMessage(HttpStatusCode.OK)
                    : new HttpResponseMessage(HttpStatusCode.Unauthorized);
            },
            authResponder: (_, _) => JsonResponse(HttpStatusCode.OK, TokenJson("new-access", "new-refresh", 3600)));

        using var response = await client.GetAsync("api/me/trips", ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, apiCalls);
        Assert.Equal("new-access", apiHandler.LastRequest?.Headers.Authorization?.Parameter);
        Assert.Equal("new-access", store.Current?.AccessToken);
    }

    [Fact]
    public async Task SendAsync_ShouldClearSessionAndReturn401_WhenRefreshReturns401()
    {
        var ct = TestContext.Current.CancellationToken;
        var store = new TokenStore(new FakeAuthSessionStorage());
        await store.Set(new AuthSession("old-access", "expired-refresh", Now.AddMinutes(30), "user@example.com"));
        var apiCalls = 0;
        var (client, _, _) = CreateClient(
            store,
            apiResponder: (_, _) =>
            {
                apiCalls++;
                return new HttpResponseMessage(HttpStatusCode.Unauthorized);
            },
            authResponder: (_, _) => new HttpResponseMessage(HttpStatusCode.Unauthorized));

        using var response = await client.GetAsync("api/me/trips", ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(1, apiCalls);
        Assert.Null(store.Current);
    }

    [Fact]
    public async Task SendAsync_ShouldKeepSessionAndReturn401_WhenRefreshFailsWithNetworkError()
    {
        var ct = TestContext.Current.CancellationToken;
        var store = new TokenStore(new FakeAuthSessionStorage());
        var original = new AuthSession("old-access", "old-refresh", Now.AddMinutes(30), "user@example.com");
        await store.Set(original);
        var (client, _, _) = CreateClient(
            store,
            apiResponder: (_, _) => new HttpResponseMessage(HttpStatusCode.Unauthorized),
            authResponder: (_, _) => throw new HttpRequestException("Network error"));

        using var response = await client.GetAsync("api/me/trips", ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(original, store.Current);
    }

    [Fact]
    public async Task SendAsync_ShouldRefreshOnlyOnce_WhenConcurrentRequestsExpireSimultaneously()
    {
        var ct = TestContext.Current.CancellationToken;
        var store = new TokenStore(new FakeAuthSessionStorage());
        await store.Set(new AuthSession("old-access", "old-refresh", Now.AddSeconds(-10), "user@example.com"));
        var refreshCalls = 0;
        var refreshStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseRefresh = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var authHandler = new StubHttpMessageHandler(async (_, token) =>
        {
            Interlocked.Increment(ref refreshCalls);
            refreshStarted.TrySetResult();
            await releaseRefresh.Task.WaitAsync(token);
            return JsonResponse(HttpStatusCode.OK, TokenJson("new-access", "new-refresh", 3600));
        });
        var authService = new AuthService(new HttpClient(authHandler) { BaseAddress = TestBaseUri });
        var seenTokens = new List<string?>();
        var apiHandler = new StubHttpMessageHandler((req, _) =>
        {
            lock (seenTokens)
            {
                seenTokens.Add(req.Headers.Authorization?.Parameter);
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        });
        var headerHandler = new AuthHeaderHandler(store, authService, new FixedTimeProvider(Now))
        {
            InnerHandler = apiHandler
        };
        using var client = new HttpClient(headerHandler) { BaseAddress = TestBaseUri };

        var first = client.GetAsync("api/me/trips", ct);
        await refreshStarted.Task.WaitAsync(ct);
        var second = client.GetAsync("api/me/trips", ct);
        releaseRefresh.SetResult();

        using var firstResponse = await first;
        using var secondResponse = await second;

        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, secondResponse.StatusCode);
        Assert.Equal(1, refreshCalls);
        Assert.Equal(["new-access", "new-access"], seenTokens);
    }

    private static (HttpClient Client, StubHttpMessageHandler ApiHandler, StubHttpMessageHandler AuthHandler)
        CreateClient(
            TokenStore store,
            Func<HttpRequestMessage, CancellationToken, HttpResponseMessage> apiResponder,
            Func<HttpRequestMessage, CancellationToken, HttpResponseMessage> authResponder)
    {
        var authHandler = new StubHttpMessageHandler((req, ct) => Task.FromResult(authResponder(req, ct)));
        var authService = new AuthService(new HttpClient(authHandler) { BaseAddress = TestBaseUri });
        var apiHandler = new StubHttpMessageHandler((req, ct) => Task.FromResult(apiResponder(req, ct)));
        var headerHandler = new AuthHeaderHandler(store, authService, new FixedTimeProvider(Now))
        {
            InnerHandler = apiHandler
        };
        var client = new HttpClient(headerHandler) { BaseAddress = TestBaseUri };
        return (client, apiHandler, authHandler);
    }

    private static string TokenJson(string accessToken, string refreshToken, long expiresIn) => $$"""
        {
            "tokenType": "Bearer",
            "accessToken": "{{accessToken}}",
            "expiresIn": {{expiresIn}},
            "refreshToken": "{{refreshToken}}"
        }
        """;

    private static HttpResponseMessage JsonResponse(HttpStatusCode statusCode, string json) =>
        new(statusCode)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    private sealed class FakeAuthSessionStorage : IAuthSessionStorage
    {
        public AuthSession? Stored { get; set; }

        public Task<AuthSession?> Get() => Task.FromResult(Stored);

        public Task Set(AuthSession session)
        {
            Stored = session;
            return Task.CompletedTask;
        }

        public Task Delete()
        {
            Stored = null;
            return Task.CompletedTask;
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        private readonly DateTimeOffset _utcNow = utcNow;

        public override DateTimeOffset GetUtcNow() => _utcNow;
    }
}
