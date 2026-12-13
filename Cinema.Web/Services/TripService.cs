using Cinema.Web.DTOs;

namespace Cinema.Web.Services;

public sealed class TripService(HttpClient httpClient)
{
    private readonly HttpClient _httpClient = httpClient;

    public async Task<ApiResult<PagedResponse<TripSummaryResponse>>> MyTrips(
        int? limit = null,
        string? cursor = null,
        CancellationToken ct = default)
    {
        List<string> queryParams = [];
        if (limit is not null)
            queryParams.Add($"limit={limit.Value}");

        if (!string.IsNullOrWhiteSpace(cursor))
            queryParams.Add($"cursor={Uri.EscapeDataString(cursor)}");

        var url = queryParams.Count > 0
            ? $"api/me/trips?{string.Join('&', queryParams)}"
            : "api/me/trips";

        try
        {
            using var response = await _httpClient.GetAsync(url, ct);
            return await ApiResponseReader.Read<PagedResponse<TripSummaryResponse>>(response, ct);
        }
        catch (HttpRequestException)
        {
            return ApiResult<PagedResponse<TripSummaryResponse>>.Fail(ApiResponseReader.NetworkErrorMessage);
        }
    }

    public async Task<ApiResult<TripSummaryResponse>> GetTrip(Guid tripId, CancellationToken ct = default)
    {
        try
        {
            using var response = await _httpClient.GetAsync($"api/trips/{tripId}", ct);
            return await ApiResponseReader.Read<TripSummaryResponse>(response, ct);
        }
        catch (HttpRequestException)
        {
            return ApiResult<TripSummaryResponse>.Fail(ApiResponseReader.NetworkErrorMessage);
        }
    }

    public async Task<ApiResult<TripSummaryResponse>> UpdateTrip(
        Guid tripId,
        UpdateTripRequest request,
        CancellationToken ct = default)
    {
        try
        {
            using var response = await _httpClient.PutAsJsonAsync(
                $"api/trips/{tripId}",
                request,
                ApiResponseReader.JsonOptions,
                ct);
            return await ApiResponseReader.Read<TripSummaryResponse>(response, ct);
        }
        catch (HttpRequestException)
        {
            return ApiResult<TripSummaryResponse>.Fail(ApiResponseReader.NetworkErrorMessage);
        }
    }

    public async Task<ApiResult<TripSummaryResponse>> CreateTrip(
        CreateTripRequest request,
        CancellationToken ct = default)
    {
        try
        {
            using var response = await _httpClient.PostAsJsonAsync(
                "api/trips",
                request,
                ApiResponseReader.JsonOptions,
                ct);
            return await ApiResponseReader.Read<TripSummaryResponse>(response, ct);
        }
        catch (HttpRequestException)
        {
            return ApiResult<TripSummaryResponse>.Fail(ApiResponseReader.NetworkErrorMessage);
        }
    }

    public async Task<ApiResult> DeleteTrip(Guid tripId, CancellationToken ct = default)
    {
        try
        {
            using var response = await _httpClient.DeleteAsync($"api/trips/{tripId}", ct);
            return await ApiResponseReader.Read(response, ct);
        }
        catch (HttpRequestException)
        {
            return ApiResult.Fail(ApiResponseReader.NetworkErrorMessage);
        }
    }
}
