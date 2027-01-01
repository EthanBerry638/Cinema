using Bunit;
using Cinema.Web.Components.Layout;
using Cinema.Web.Models;
using Cinema.Web.Services;
using Cinema.Web.Tests.Fakes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Cinema.Web.Tests.UnitTests.ComponentTests;

public sealed class MainLayoutTests : BunitContext
{
    private static readonly DateTimeOffset Now = new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);

    private readonly FakeAuthSessionStorage _storage = new();
    private readonly TokenStore _tokenStore;

    private NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();

    public MainLayoutTests()
    {
        _tokenStore = new TokenStore(_storage);

        Services.AddSingleton(_tokenStore);
        Services.RemoveAll<IAuthorizationService>();
        Services.AddAuthorizationCore();
        Services.AddCascadingAuthenticationState();
        Services.AddScoped<AuthenticationStateProvider, CinemaAuthenticationStateProvider>();
    }

    [Fact]
    public void MainLayout_ShouldShowLoginAndRegisterLinks_WhenUserIsNotSignedIn()
    {
        var cut = Render<MainLayout>();

        Assert.Single(cut.FindAll("a[href='/login']"));
        Assert.Single(cut.FindAll("a[href='/register']"));
        Assert.Empty(cut.FindAll("button.nav-button"));
    }

    [Fact]
    public async Task MainLayout_ShouldShowLogoutButton_WhenUserIsSignedIn()
    {
        await _tokenStore.Set(new AuthSession("access-123", "refresh-456", Now.AddMinutes(30), "user@example.com"));

        var cut = Render<MainLayout>();

        Assert.Empty(cut.FindAll("a[href='/login']"));
        Assert.Empty(cut.FindAll("a[href='/register']"));
        Assert.Equal("Log out", cut.Find("button.nav-button").TextContent.Trim());
    }

    [Fact]
    public async Task Logout_ShouldClearTokenStoreAndNavigateToRoot()
    {
        await _tokenStore.Set(new AuthSession("access-123", "refresh-456", Now.AddMinutes(30), "user@example.com"));
        Navigation.NavigateTo("/somewhere");
        var cut = Render<MainLayout>();

        await cut.Find("button.nav-button").ClickAsync();

        Assert.Null(_tokenStore.Current);
        Assert.Equal("http://localhost/", Navigation.Uri);
        Assert.Single(cut.FindAll("a[href='/login']"));
        Assert.Single(cut.FindAll("a[href='/register']"));
        Assert.Empty(cut.FindAll("button.nav-button"));
    }
}
