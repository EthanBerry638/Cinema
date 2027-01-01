using Cinema.Web.DTOs;

namespace Cinema.Web.Services;

public sealed class MovieService(HttpClient httpClient)
{
    private readonly HttpClient _httpClient = httpClient;

    public async Task<ApiResult<PagedResponse<MovieSummaryResponse>>> GetMovies(
        int? limit = null,
        string? cursor = null,
        string? search = null,
        CancellationToken ct = default)
    {
        List<string> queryParams = [];
        if (limit is not null) queryParams.Add($"limit={limit.Value}");

        if (!string.IsNullOrWhiteSpace(cursor)) queryParams.Add($"cursor={Uri.EscapeDataString(cursor)}");

        if (!string.IsNullOrWhiteSpace(search)) queryParams.Add($"search={Uri.EscapeDataString(search)}");

        var url = queryParams.Count > 0
            ? $"api/movies?{string.Join('&', queryParams)}"
            : "api/movies";

        try
        {
            using var response = await _httpClient.GetAsync(url, ct);
            return await ApiResponseReader.Read<PagedResponse<MovieSummaryResponse>>(response, ct);
        }
        catch (HttpRequestException)
        {
            return ApiResult<PagedResponse<MovieSummaryResponse>>.Fail(ApiResponseReader.NetworkErrorMessage);
        }
    }

    public async Task<ApiResult<MovieDetailsResponse>> GetMovie(Guid movieId, CancellationToken ct = default)
    {
        try
        {
            using var response = await _httpClient.GetAsync($"api/movies/{movieId}", ct);
            return await ApiResponseReader.Read<MovieDetailsResponse>(response, ct);
        }
        catch (HttpRequestException)
        {
            return ApiResult<MovieDetailsResponse>.Fail(ApiResponseReader.NetworkErrorMessage);
        }
    }
}
