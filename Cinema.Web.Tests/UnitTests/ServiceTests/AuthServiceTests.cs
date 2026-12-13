using System.Net;
using System.Text;
using Cinema.Web.DTOs;
using Cinema.Web.Services;
using Cinema.Web.Tests.Fakes;

namespace Cinema.Web.Tests.UnitTests.ServiceTests;

public sealed class AuthServiceTests
{
    private static readonly Uri TestBaseUri = new("https://test.local/");

    [Fact]
    public async Task Register_ShouldReturnSuccess_WhenApiReturns200()
    {
        var ct = TestContext.Current.CancellationToken;
        var (service, handler) = CreateService((_, _) => new HttpResponseMessage(HttpStatusCode.OK));

        var result = await service.Register(new RegisterRequest("user@example.com", "Password123!"), ct);

        Assert.True(result.IsSuccess);
        Assert.Equal(HttpMethod.Post, handler.LastRequest?.Method);
        Assert.Equal("/api/auth/register", handler.LastRequest?.RequestUri?.PathAndQuery);
    }

    [Fact]
    public async Task Register_ShouldReturnValidationErrors_WhenApiReturns400()
    {
        var ct = TestContext.Current.CancellationToken;
        var problemJson = """
            {
                "title": "One or more validation errors occurred.",
                "status": 400,
                "errors": {
                    "DuplicateUserName": ["Username 'user@example.com' is already taken."]
                }
            }
            """;
        var (service, _) = CreateService((_, _) => ProblemResponse(HttpStatusCode.BadRequest, problemJson));

        var result = await service.Register(new RegisterRequest("user@example.com", "Password123!"), ct);

        Assert.False(result.IsSuccess);
        Assert.Equal(HttpStatusCode.BadRequest, result.StatusCode);
        Assert.NotNull(result.ValidationErrors);
        Assert.Contains("DuplicateUserName", result.ValidationErrors.Keys);
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task Register_ShouldReturnFailure_WhenApiReturnsErrorStatus(HttpStatusCode statusCode)
    {
        var ct = TestContext.Current.CancellationToken;
        var (service, _) = CreateService((_, _) => new HttpResponseMessage(statusCode));

        var result = await service.Register(new RegisterRequest("user@example.com", "Password123!"), ct);

        Assert.False(result.IsSuccess);
        Assert.Equal(statusCode, result.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task Register_ShouldReturnFailure_WhenHttpRequestExceptionThrown()
    {
        var ct = TestContext.Current.CancellationToken;
        var (service, _) = CreateService((_, _) => throw new HttpRequestException("Connection refused"));

        var result = await service.Register(new RegisterRequest("user@example.com", "Password123!"), ct);

        Assert.False(result.IsSuccess);
        Assert.Null(result.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task Login_ShouldReturnSuccessWithTokens_WhenApiReturns200()
    {
        var ct = TestContext.Current.CancellationToken;
        var (service, handler) = CreateService((_, _) => JsonResponse(HttpStatusCode.OK, TokenJson()));

        var result = await service.Login(new LoginRequest("user@example.com", "Password123!"), ct);

        Assert.True(result.IsSuccess);
        Assert.Equal(new AuthTokenResponse("Bearer", "access-123", 3600, "refresh-456"), result.Data);
        Assert.Equal(HttpMethod.Post, handler.LastRequest?.Method);
        Assert.Equal("/api/auth/login", handler.LastRequest?.RequestUri?.PathAndQuery);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task Login_ShouldReturnFailure_WhenApiReturnsErrorStatus(HttpStatusCode statusCode)
    {
        var ct = TestContext.Current.CancellationToken;
        var (service, _) = CreateService((_, _) => new HttpResponseMessage(statusCode));

        var result = await service.Login(new LoginRequest("user@example.com", "wrong"), ct);

        Assert.False(result.IsSuccess);
        Assert.Equal(statusCode, result.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task Login_ShouldReturnFailure_WhenResponseJsonIsInvalid()
    {
        var ct = TestContext.Current.CancellationToken;
        var (service, _) = CreateService((_, _) => JsonResponse(HttpStatusCode.OK, "not-json"));

        var result = await service.Login(new LoginRequest("user@example.com", "Password123!"), ct);

        Assert.False(result.IsSuccess);
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task Login_ShouldReturnFailure_WhenHttpRequestExceptionThrown()
    {
        var ct = TestContext.Current.CancellationToken;
        var (service, _) = CreateService((_, _) => throw new HttpRequestException("Network error"));

        var result = await service.Login(new LoginRequest("user@example.com", "Password123!"), ct);

        Assert.False(result.IsSuccess);
        Assert.Null(result.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task Login_ShouldThrowOperationCanceled_WhenCancellationTokenIsCancelled()
    {
        var ct = new CancellationToken(canceled: true);
        var (service, _) = CreateService((_, token) =>
        {
            token.ThrowIfCancellationRequested();
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.Login(new LoginRequest("user@example.com", "Password123!"), ct));
    }

    [Fact]
    public async Task Refresh_ShouldReturnSuccessWithTokens_WhenApiReturns200()
    {
        var ct = TestContext.Current.CancellationToken;
        var (service, handler) = CreateService((_, _) => JsonResponse(HttpStatusCode.OK, TokenJson()));

        var result = await service.Refresh(new RefreshRequest("old-refresh"), ct);

        Assert.True(result.IsSuccess);
        Assert.Equal(new AuthTokenResponse("Bearer", "access-123", 3600, "refresh-456"), result.Data);
        Assert.Equal(HttpMethod.Post, handler.LastRequest?.Method);
        Assert.Equal("/api/auth/refresh", handler.LastRequest?.RequestUri?.PathAndQuery);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task Refresh_ShouldReturnFailure_WhenApiReturnsErrorStatus(HttpStatusCode statusCode)
    {
        var ct = TestContext.Current.CancellationToken;
        var (service, _) = CreateService((_, _) => new HttpResponseMessage(statusCode));

        var result = await service.Refresh(new RefreshRequest("expired-refresh"), ct);

        Assert.False(result.IsSuccess);
        Assert.Equal(statusCode, result.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task Refresh_ShouldReturnFailure_WhenHttpRequestExceptionThrown()
    {
        var ct = TestContext.Current.CancellationToken;
        var (service, _) = CreateService((_, _) => throw new HttpRequestException("Network error"));

        var result = await service.Refresh(new RefreshRequest("refresh-456"), ct);

        Assert.False(result.IsSuccess);
        Assert.Null(result.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task GetUserInfo_ShouldSendBearerHeaderAndReturnUserInfo_WhenApiReturns200()
    {
        var ct = TestContext.Current.CancellationToken;
        var json = """{"email":"user@example.com","isEmailConfirmed":false}""";
        var (service, handler) = CreateService((_, _) => JsonResponse(HttpStatusCode.OK, json));

        var result = await service.GetUserInfo("access-123", ct);

        Assert.True(result.IsSuccess);
        Assert.Equal(new UserInfoResponse("user@example.com", false), result.Data);
        Assert.Equal(HttpMethod.Get, handler.LastRequest?.Method);
        Assert.Equal("/api/auth/manage/info", handler.LastRequest?.RequestUri?.PathAndQuery);
        Assert.Equal("Bearer", handler.LastRequest?.Headers.Authorization?.Scheme);
        Assert.Equal("access-123", handler.LastRequest?.Headers.Authorization?.Parameter);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task GetUserInfo_ShouldReturnFailure_WhenApiReturnsErrorStatus(HttpStatusCode statusCode)
    {
        var ct = TestContext.Current.CancellationToken;
        var (service, _) = CreateService((_, _) => new HttpResponseMessage(statusCode));

        var result = await service.GetUserInfo("access-123", ct);

        Assert.False(result.IsSuccess);
        Assert.Equal(statusCode, result.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public async Task GetUserInfo_ShouldReturnFailure_WhenHttpRequestExceptionThrown()
    {
        var ct = TestContext.Current.CancellationToken;
        var (service, _) = CreateService((_, _) => throw new HttpRequestException("Network error"));

        var result = await service.GetUserInfo("access-123", ct);

        Assert.False(result.IsSuccess);
        Assert.Null(result.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    private static (AuthService Service, StubHttpMessageHandler Handler) CreateService(
        Func<HttpRequestMessage, CancellationToken, HttpResponseMessage> responder)
    {
        var handler = new StubHttpMessageHandler((req, ct) => Task.FromResult(responder(req, ct)));
        var client = new HttpClient(handler)
        {
            BaseAddress = TestBaseUri
        };
        return (new AuthService(client), handler);
    }

    private static string TokenJson() => """
        {
            "tokenType": "Bearer",
            "accessToken": "access-123",
            "expiresIn": 3600,
            "refreshToken": "refresh-456"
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
