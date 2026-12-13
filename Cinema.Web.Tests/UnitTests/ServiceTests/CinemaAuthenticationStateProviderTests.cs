using System.Security.Claims;
using Cinema.Web.Models;
using Cinema.Web.Services;
using Microsoft.AspNetCore.Components.Authorization;

namespace Cinema.Web.Tests.UnitTests.ServiceTests;

public sealed class CinemaAuthenticationStateProviderTests
{
    private static readonly AuthSession SampleSession = new(
        "access-123",
        "refresh-456",
        new DateTimeOffset(2026, 12, 13, 12, 0, 0, TimeSpan.Zero),
        "user@example.com");

    [Fact]
    public async Task GetAuthenticationStateAsync_ShouldReturnAnonymous_WhenNoSessionExists()
    {
        var store = new TokenStore(new FakeAuthSessionStorage());
        using var provider = new CinemaAuthenticationStateProvider(store);

        var state = await provider.GetAuthenticationStateAsync();

        Assert.False(state.User.Identity?.IsAuthenticated);
    }

    [Fact]
    public async Task GetAuthenticationStateAsync_ShouldReturnAuthenticatedUser_WhenSessionExists()
    {
        var store = new TokenStore(new FakeAuthSessionStorage());
        await store.Set(SampleSession);
        using var provider = new CinemaAuthenticationStateProvider(store);

        var state = await provider.GetAuthenticationStateAsync();

        Assert.True(state.User.Identity?.IsAuthenticated);
        Assert.Equal("user@example.com", state.User.Identity?.Name);
        Assert.Equal("user@example.com", state.User.FindFirstValue(ClaimTypes.Email));
    }

    [Fact]
    public async Task AuthenticationStateChanged_ShouldNotifyWithUpdatedState_WhenTokenStoreChanges()
    {
        var store = new TokenStore(new FakeAuthSessionStorage());
        using var provider = new CinemaAuthenticationStateProvider(store);
        List<AuthenticationState> notifications = [];
        provider.AuthenticationStateChanged += async task => notifications.Add(await task);

        await store.Set(SampleSession);
        await store.Clear();

        Assert.Equal(2, notifications.Count);
        Assert.True(notifications[0].User.Identity?.IsAuthenticated);
        Assert.Equal("user@example.com", notifications[0].User.Identity?.Name);
        Assert.False(notifications[1].User.Identity?.IsAuthenticated);
    }

    [Fact]
    public async Task Dispose_ShouldUnsubscribeFromTokenStore()
    {
        var store = new TokenStore(new FakeAuthSessionStorage());
        var provider = new CinemaAuthenticationStateProvider(store);
        var notificationCount = 0;
        provider.AuthenticationStateChanged += _ => notificationCount++;

        provider.Dispose();
        await store.Set(SampleSession);

        Assert.Equal(0, notificationCount);
    }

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
}
