using System.Net.Http.Headers;
using Cinema.Web.DTOs;

namespace Cinema.Web.Services;

public sealed class AuthService(HttpClient httpClient)
{
    private readonly HttpClient _httpClient = httpClient;

    public async Task<ApiResult> Register(RegisterRequest request, CancellationToken ct = default)
    {
        try
        {
            using var response = await _httpClient.PostAsJsonAsync(
                "api/auth/register",
                request,
                ApiResponseReader.JsonOptions,
                ct);
            return await ApiResponseReader.Read(response, ct);
        }
        catch (HttpRequestException)
        {
            return ApiResult.Fail(ApiResponseReader.NetworkErrorMessage);
        }
    }

    public async Task<ApiResult<AuthTokenResponse>> Login(LoginRequest request, CancellationToken ct = default)
    {
        try
        {
            using var response = await _httpClient.PostAsJsonAsync(
                "api/auth/login",
                request,
                ApiResponseReader.JsonOptions,
                ct);
            return await ApiResponseReader.Read<AuthTokenResponse>(response, ct);
        }
        catch (HttpRequestException)
        {
            return ApiResult<AuthTokenResponse>.Fail(ApiResponseReader.NetworkErrorMessage);
        }
    }

    public async Task<ApiResult<AuthTokenResponse>> Refresh(RefreshRequest request, CancellationToken ct = default)
    {
        try
        {
            using var response = await _httpClient.PostAsJsonAsync(
                "api/auth/refresh",
                request,
                ApiResponseReader.JsonOptions,
                ct);
            return await ApiResponseReader.Read<AuthTokenResponse>(response, ct);
        }
        catch (HttpRequestException)
        {
            return ApiResult<AuthTokenResponse>.Fail(ApiResponseReader.NetworkErrorMessage);
        }
    }

    public async Task<ApiResult<UserInfoResponse>> GetUserInfo(string accessToken, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "api/auth/manage/info");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        try
        {
            using var response = await _httpClient.SendAsync(request, ct);
            return await ApiResponseReader.Read<UserInfoResponse>(response, ct);
        }
        catch (HttpRequestException)
        {
            return ApiResult<UserInfoResponse>.Fail(ApiResponseReader.NetworkErrorMessage);
        }
    }
}
