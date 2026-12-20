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

public sealed class RegisterTests : BunitContext
{
    private static readonly Uri TestBaseUri = new("https://test.local/");
    private static readonly DateTimeOffset Now = new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);

    private readonly FakeAuthSessionStorage _storage = new();
    private readonly TokenStore _tokenStore;

    private NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();

    public RegisterTests()
    {
        _tokenStore = new TokenStore(_storage);

        Services.AddSingleton(_tokenStore);
    }

    [Fact]
    public async Task Register_ShouldRedirectToLogin_WhenRegistrationSuccessful()
    {
        RegisterRequest? sentRequest = null;
        var handler = RegisterAuthHandler(async (req, ct) =>
        {
            sentRequest = await req.Content!.ReadFromJsonAsync<RegisterRequest>(cancellationToken: ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        Navigation.NavigateTo("/register");
        var cut = Render<Register>();

        await FillForm(cut, "  user@example.com  ", "Password123!", "Password123!");
        await cut.Find("form").SubmitAsync();

        Assert.Equal(HttpMethod.Post, handler.LastRequest?.Method);
        Assert.Equal("/api/auth/register", handler.LastRequest?.RequestUri?.PathAndQuery);
        Assert.Equal(new RegisterRequest("user@example.com", "Password123!"), sentRequest);
        Assert.Null(_tokenStore.Current);
        Assert.Equal("http://localhost/login?registered=true", Navigation.Uri);
    }

    [Fact]
    public async Task Register_ShouldFailValidation_WhenConfirmPasswordIsNotTheSameAsPassword()
    {
        var handler = RegisterAuthService((_, _) => throw new InvalidOperationException("Register should not be called."));
        Navigation.NavigateTo("/register");
        var cut = Render<Register>();

        await FillForm(cut, "user@example.com", "Password123!", "Different123!");
        await cut.Find("form").SubmitAsync();
        var messages = cut.FindAll(".validation-message");

        Assert.Null(handler.LastRequest);
        Assert.Equal("http://localhost/register", Navigation.Uri);
        Assert.Single(messages);
        Assert.False(cut.Find("button[type='submit']").HasAttribute("disabled"));
    }

    [Fact]
    public async Task Register_ShouldFailValidation_WhenEmailIsNotValid()
    {
        var handler = RegisterAuthService((_, _) => throw new InvalidOperationException("Register should not be called."));
        Navigation.NavigateTo("/register");
        var cut = Render<Register>();

        await FillForm(cut, "not-an-email", "Password123!", "Password123!");
        await cut.Find("form").SubmitAsync();
        var messages = cut.FindAll(".validation-message");

        Assert.Null(handler.LastRequest);
        Assert.Equal("http://localhost/register", Navigation.Uri);
        Assert.Single(messages);
        Assert.False(cut.Find("button[type='submit']").HasAttribute("disabled"));
    }

    [Theory]
    [InlineData("", "", "")]
    [InlineData("", "Password123!", "Password123!")]
    [InlineData("user@example.com", "", "Password123!")]
    [InlineData("user@example.com", "Password123!", "")]
    [InlineData("user@example.com", "", "")]
    public async Task Register_ShouldFailValidation_WhenInputsAreBlank(
        string email,
        string password,
        string confirmPassword)
    {
        var handler = RegisterAuthService((_, _) => throw new InvalidOperationException("Register should not be called."));
        Navigation.NavigateTo("/register");
        var cut = Render<Register>();

        await FillForm(cut, email, password, confirmPassword);
        await cut.Find("form").SubmitAsync();
        var messages = cut.FindAll(".validation-message");

        Assert.Null(handler.LastRequest);
        Assert.Equal("http://localhost/register", Navigation.Uri);
        Assert.NotEmpty(messages);
        Assert.False(cut.Find("button[type='submit']").HasAttribute("disabled"));
    }

    [Fact]
    public async Task Register_ShouldBlockSubmitButton_WhenRequestIsInFlight()
    {
        var requestCount = 0;
        var tcs = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        RegisterAuthHandler((_, _) =>
        {
            requestCount++;
            return tcs.Task;
        });
        Navigation.NavigateTo("/register");
        var cut = Render<Register>();

        await FillForm(cut, "user@example.com", "Password123!", "Password123!");
        var submitTask = cut.Find("form").SubmitAsync();

        var inFlightButton = cut.Find("button[type='submit']");
        Assert.True(inFlightButton.HasAttribute("disabled"));

        await cut.Find("form").SubmitAsync();
        Assert.Equal(1, requestCount);

        tcs.SetResult(new HttpResponseMessage(HttpStatusCode.InternalServerError));
        await submitTask;

        var settledButton = cut.Find("button[type='submit']");
        Assert.False(settledButton.HasAttribute("disabled"));
    }

    [Fact]
    public async Task Register_ShouldReturnMultipleErrorMessages_WhenApiReturnsMultipleErrors()
    {
        var problemJson = """
            {
                "title": "One or more validation errors occurred.",
                "status": 400,
                "errors": {
                    "PasswordTooShort": ["Passwords must be at least 6 characters."],
                    "PasswordRequiresUpper": ["Passwords must have at least one uppercase ('A'-'Z')."],
                    "PasswordRequiresDigit": ["Passwords must have at least one digit ('0'-'9')."]
                }
            }
            """;
        var handler = RegisterAuthService((_, _) => ProblemResponse(HttpStatusCode.BadRequest, problemJson));
        Navigation.NavigateTo("/register");
        var cut = Render<Register>();

        await FillForm(cut, "user@example.com", "abc", "abc");
        await cut.Find("form").SubmitAsync();
        var alerts = cut.FindAll("[role='alert']");
        var alertText = string.Join(" ", alerts.Select(a => a.TextContent));

        Assert.Equal(HttpMethod.Post, handler.LastRequest?.Method);
        Assert.Equal("/api/auth/register", handler.LastRequest?.RequestUri?.PathAndQuery);
        Assert.Equal("http://localhost/register", Navigation.Uri);
        Assert.Contains("Passwords must be at least 6 characters.", alertText);
        Assert.Contains("Passwords must have at least one uppercase ('A'-'Z').", alertText);
        Assert.Contains("Passwords must have at least one digit ('0'-'9').", alertText);
        Assert.False(cut.Find("button[type='submit']").HasAttribute("disabled"));
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task Register_ShouldDisplayErrorMessage_WhenApiReturnsUnexpectedStatusCode(HttpStatusCode statusCode)
    {
        var handler = RegisterAuthService((_, _) => new HttpResponseMessage(statusCode));
        Navigation.NavigateTo("/register");
        var cut = Render<Register>();

        await FillForm(cut, "user@example.com", "Password123!", "Password123!");
        await cut.Find("form").SubmitAsync();
        var alert = cut.Find("[role='alert']");

        Assert.Equal(HttpMethod.Post, handler.LastRequest?.Method);
        Assert.Equal("/api/auth/register", handler.LastRequest?.RequestUri?.PathAndQuery);
        Assert.Equal("http://localhost/register", Navigation.Uri);
        Assert.False(string.IsNullOrWhiteSpace(alert.TextContent));
        Assert.False(cut.Find("button[type='submit']").HasAttribute("disabled"));
    }

    [Fact]
    public async Task Register_ShouldClearPreviousValidationMessages_WhenSubmittingAgain()
    {
        var problemJson = """
            {
                "title": "One or more validation errors occurred.",
                "status": 400,
                "errors": {
                    "PasswordTooShort": ["Passwords must be at least 6 characters."]
                }
            }
            """;
        var attempt = 0;
        var secondResponse = new TaskCompletionSource<HttpResponseMessage>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        RegisterAuthHandler((_, _) =>
        {
            attempt++;
            return attempt == 1
                ? Task.FromResult(ProblemResponse(HttpStatusCode.BadRequest, problemJson))
                : secondResponse.Task;
        });
        Navigation.NavigateTo("/register");
        var cut = Render<Register>();

        await FillForm(cut, "user@example.com", "abc", "abc");
        await cut.Find("form").SubmitAsync();

        Assert.NotEmpty(cut.FindAll("[role='alert']"));

        await FillForm(cut, "user@example.com", "Password123!", "Password123!");
        var retryTask = cut.Find("form").SubmitAsync();

        Assert.Empty(cut.FindAll("[role='alert']"));

        secondResponse.SetResult(new HttpResponseMessage(HttpStatusCode.OK));
        await retryTask;

        Assert.Equal("http://localhost/login?registered=true", Navigation.Uri);
    }

    [Fact]
    public async Task Register_ShouldDisplayDuplicateEmail_WhenDuplicateEmailIsUsed()
    {
        var problemJson = """
            {
                "title": "One or more validation errors occurred.",
                "status": 400,
                "errors": {
                    "DuplicateUserName": ["Username 'user@example.com' is already taken."]
                }
            }
            """;
        var handler = RegisterAuthService((_, _) => ProblemResponse(HttpStatusCode.BadRequest, problemJson));
        Navigation.NavigateTo("/register");
        var cut = Render<Register>();

        await FillForm(cut, "user@example.com", "Password123!", "Password123!");
        await cut.Find("form").SubmitAsync();
        var alerts = cut.FindAll("[role='alert']");
        var alertText = string.Join(" ", alerts.Select(a => a.TextContent));

        Assert.Equal(HttpMethod.Post, handler.LastRequest?.Method);
        Assert.Equal("/api/auth/register", handler.LastRequest?.RequestUri?.PathAndQuery);
        Assert.Equal("http://localhost/register", Navigation.Uri);
        Assert.NotEmpty(alerts);
        Assert.Contains("email", alertText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Username", alertText, StringComparison.OrdinalIgnoreCase);
        Assert.False(cut.Find("button[type='submit']").HasAttribute("disabled"));
    }

    [Fact]
    public void Register_ShouldRenderLinkToLogin()
    {
        RegisterAuthService((_, _) => throw new InvalidOperationException("Register should not be called."));
        Navigation.NavigateTo("/register");

        var cut = Render<Register>();
        var loginLink = cut.Find("a[href='/login']");

        Assert.False(string.IsNullOrWhiteSpace(loginLink.TextContent));
    }

    [Fact]
    public async Task OnInitialized_ShouldRedirectToRoot_WhenAlreadyLoggedIn()
    {
        await _tokenStore.Set(new AuthSession("access-123", "refresh-456", Now.AddMinutes(30), "user@example.com"));
        var handler = RegisterAuthService((_, _) => throw new InvalidOperationException("Register should not be called."));
        Navigation.NavigateTo("/register");

        Render<Register>();

        Assert.Equal("http://localhost/", Navigation.Uri);
        Assert.Null(handler.LastRequest);
    }

    private static async Task FillForm(
        IRenderedComponent<Register> cut,
        string email,
        string password,
        string confirmPassword)
    {
        await cut.Find("input[type='email']").ChangeAsync(email);
        var passwordInputs = cut.FindAll("input[type='password']");
        Assert.Equal(2, passwordInputs.Count);
        await passwordInputs[0].ChangeAsync(password);
        await cut.FindAll("input[type='password']")[1].ChangeAsync(confirmPassword);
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

    private static HttpResponseMessage ProblemResponse(HttpStatusCode statusCode, string json) =>
        new(statusCode)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/problem+json")
        };
}
