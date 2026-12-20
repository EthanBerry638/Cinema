using System.Net;
using System.Net.Http.Json;
using System.Text;
using Bunit;
using Cinema.Web.Components.Pages;
using Cinema.Web.DTOs;
using Cinema.Web.Models;
using Cinema.Web.Services;
using Cinema.Web.Tests.Fakes;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Cinema.Web.Tests.UnitTests.ComponentTests;

public sealed class LoginTests : BunitContext
{
    private static readonly Uri TestBaseUri = new("https://test.local/");
    private static readonly DateTimeOffset Now = new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);

    private readonly FakeAuthSessionStorage _storage = new();
    private readonly TokenStore _tokenStore;
    private readonly FixedTimeProvider _timeProvider = new(Now);

    private NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();

    public LoginTests()
    {
        _tokenStore = new TokenStore(_storage);

        Services.AddSingleton(_tokenStore);
        Services.AddSingleton<TimeProvider>(_timeProvider);
    }

    [Fact]
    public async Task Login_ShouldSendRequestToApiAndNavigateToRoot_WhenEmailAndPasswordAreValid()
    {
        LoginRequest? sentRequest = null;
        var handler = RegisterAuthHandler(async (req, ct) =>
        {
            sentRequest = await req.Content!.ReadFromJsonAsync<LoginRequest>(cancellationToken: ct);
            return JsonResponse(HttpStatusCode.OK, TokenJson());
        });
        Navigation.NavigateTo("/login");
        var cut = Render<Login>();

        await cut.Find("input[type='email']").ChangeAsync("  user@example.com  ");
        await cut.Find("input[type='password']").ChangeAsync("Password123!");
        await cut.Find("form").SubmitAsync();

        Assert.Equal(HttpMethod.Post, handler.LastRequest?.Method);
        Assert.Equal("/api/auth/login", handler.LastRequest?.RequestUri?.PathAndQuery);
        Assert.Equal(new LoginRequest("user@example.com", "Password123!"), sentRequest);
        Assert.NotNull(_tokenStore.Current);
        Assert.Equal("access-123", _tokenStore.Current.AccessToken);
        Assert.Equal("refresh-456", _tokenStore.Current.RefreshToken);
        Assert.Equal(Now.AddSeconds(3600), _tokenStore.Current.ExpiresAtUtc);
        Assert.Equal("user@example.com", _tokenStore.Current.Email);
        Assert.Equal("http://localhost/", Navigation.Uri);
    }

    [Theory]
    [InlineData("", "", 2)]
    [InlineData("not-an-email", "Password123!", 1)]
    [InlineData("user@example.com", "", 1)]
    public async Task Login_ShouldNotSendRequestToApiAndShowErrorMessage_WhenEmailOrPasswordAreInvalid(
        string email,
        string password,
        int expectedErrorCount)
    {
        var handler = RegisterAuthService((_, _) => throw new InvalidOperationException("Login should not be called."));
        Navigation.NavigateTo("/login");
        var cut = Render<Login>();

        await cut.Find("input[type='email']").ChangeAsync(email);
        await cut.Find("input[type='password']").ChangeAsync(password);
        await cut.Find("form").SubmitAsync();
        var messages = cut.FindAll(".validation-message");

        Assert.Null(handler.LastRequest);
        Assert.Null(_tokenStore.Current);
        Assert.Equal("http://localhost/login", Navigation.Uri);
        Assert.Equal(expectedErrorCount, messages.Count);
        Assert.False(cut.Find("button[type='submit']").HasAttribute("disabled"));
    }

    [Fact]
    public async Task Login_ShouldDisplayErrorMessage_WhenApiReturnsUnauthorized()
    {
        var handler = RegisterAuthService((_, _) => new HttpResponseMessage(HttpStatusCode.Unauthorized));
        Navigation.NavigateTo("/login");
        var cut = Render<Login>();

        await cut.Find("input[type='email']").ChangeAsync("user@example.com");
        await cut.Find("input[type='password']").ChangeAsync("Password123!");
        await cut.Find("form").SubmitAsync();
        var message = cut.Find("[role='alert']");

        Assert.Equal(HttpMethod.Post, handler.LastRequest?.Method);
        Assert.Equal("/api/auth/login", handler.LastRequest?.RequestUri?.PathAndQuery);
        Assert.Null(_tokenStore.Current);
        Assert.Equal("http://localhost/login", Navigation.Uri);
        Assert.Equal("Invalid email or password", message.TextContent);
        Assert.False(cut.Find("button[type='submit']").HasAttribute("disabled"));
    }

    [Fact]
    public async Task Login_ShouldDisplayErrorMessage_WhenApiReturnsError()
    {
        var handler = RegisterAuthService((_, _) => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        Navigation.NavigateTo("/login");
        var cut = Render<Login>();

        await cut.Find("input[type='email']").ChangeAsync("user@example.com");
        await cut.Find("input[type='password']").ChangeAsync("Password123!");
        await cut.Find("form").SubmitAsync();
        var message = cut.Find("[role='alert']");

        Assert.Equal(HttpMethod.Post, handler.LastRequest?.Method);
        Assert.Equal("/api/auth/login", handler.LastRequest?.RequestUri?.PathAndQuery);
        Assert.Null(_tokenStore.Current);
        Assert.Equal("http://localhost/login", Navigation.Uri);
        Assert.False(string.IsNullOrWhiteSpace(message.TextContent));
        Assert.NotEqual("Invalid email or password", message.TextContent);
        Assert.False(cut.Find("button[type='submit']").HasAttribute("disabled"));
    }

    [Fact]
    public async Task Login_ShouldClearPreviousErrorMessage_WhenSubmittingAgain()
    {
        var attempt = 0;
        var secondResponse = new TaskCompletionSource<HttpResponseMessage>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        RegisterAuthHandler((_, _) =>
        {
            attempt++;
            return attempt == 1
                ? Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized))
                : secondResponse.Task;
        });
        Navigation.NavigateTo("/login");
        var cut = Render<Login>();

        await cut.Find("input[type='email']").ChangeAsync("user@example.com");
        await cut.Find("input[type='password']").ChangeAsync("WrongPassword!");
        await cut.Find("form").SubmitAsync();

        Assert.Single(cut.FindAll("[role='alert']"));

        await cut.Find("input[type='password']").ChangeAsync("Password123!");
        var retryTask = cut.Find("form").SubmitAsync();

        Assert.Empty(cut.FindAll("[role='alert']"));

        secondResponse.SetResult(JsonResponse(HttpStatusCode.OK, TokenJson()));
        await retryTask;

        Assert.Equal("http://localhost/", Navigation.Uri);
    }

    [Fact]
    public async Task Login_ShouldDisableButtonAndShowLoadingText_WhileRequestIsInFlight()
    {
        var requestCount = 0;
        var tcs = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        RegisterAuthHandler((_, _) =>
        {
            requestCount++;
            return tcs.Task;
        });
        Navigation.NavigateTo("/login");
        var cut = Render<Login>();

        await cut.Find("input[type='email']").ChangeAsync("user@example.com");
        await cut.Find("input[type='password']").ChangeAsync("Password123!");
        var submitTask = cut.Find("form").SubmitAsync();

        var inFlightButton = cut.Find("button[type='submit']");
        Assert.True(inFlightButton.HasAttribute("disabled"));
        Assert.Equal("Logging in", inFlightButton.TextContent.Trim());

        await cut.Find("form").SubmitAsync();
        Assert.Equal(1, requestCount);

        tcs.SetResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
        await submitTask;

        var settledButton = cut.Find("button[type='submit']");
        Assert.False(settledButton.HasAttribute("disabled"));
        Assert.Equal("Log in", settledButton.TextContent.Trim());
    }

    [Fact]
    public void Login_ShouldRenderLinkToRegister()
    {
        RegisterAuthService((_, _) => throw new InvalidOperationException("Login should not be called."));
        Navigation.NavigateTo("/login");

        var cut = Render<Login>();
        var registerLink = cut.Find("a[href='/register']");

        Assert.False(string.IsNullOrWhiteSpace(registerLink.TextContent));
    }

    [Fact]
    public void Login_ShouldDisplaySuccessfulRegistrationMessage_WhenRegisterRedirectsToLogin()
    {
        RegisterAuthService((_, _) => throw new InvalidOperationException("Login should not be called."));
        Navigation.NavigateTo("/login?registered=true");

        var cut = Render<Login>();
        var statusMessage = cut.Find("[role='status']");

        Assert.False(string.IsNullOrWhiteSpace(statusMessage.TextContent));
        Assert.Empty(cut.FindAll("[role='alert']"));
    }

    [Fact]
    public async Task OnInitialized_ShouldRedirectToRoot_WhenUserIsAlreadySignedIn()
    {
        await _tokenStore.Set(new AuthSession("access-123", "refresh-456", Now.AddMinutes(30), "user@example.com"));
        var handler = RegisterAuthService((_, _) => throw new InvalidOperationException("Login should not be called."));
        Navigation.NavigateTo("/login");

        Render<Login>();

        Assert.Equal("http://localhost/", Navigation.Uri);
        Assert.Null(handler.LastRequest);
    }

    private StubHttpMessageHandler RegisterAuthService(
        Func<HttpRequestMessage, CancellationToken, HttpResponseMessage> responder) =>
        RegisterAuthHandler((req, ct) => Task.FromResult(responder(req, ct)));

    private StubHttpMessageHandler RegisterAuthHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
    {
        var handler = new StubHttpMessageHandler(responder);
        var client = new HttpClient(handler) { BaseAddress = TestBaseUri };
        Services.AddSingleton(new AuthService(client));
        return handler;
    }

    private static HttpResponseMessage JsonResponse(HttpStatusCode statusCode, string json) =>
        new(statusCode)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    private static string TokenJson(
        string accessToken = "access-123",
        string refreshToken = "refresh-456",
        long expiresIn = 3600) => $$"""
        {
            "tokenType": "Bearer",
            "accessToken": "{{accessToken}}",
            "expiresIn": {{expiresIn}},
            "refreshToken": "{{refreshToken}}"
        }
        """;
}
