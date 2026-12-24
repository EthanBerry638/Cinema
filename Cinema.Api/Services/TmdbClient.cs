using System.Net;
using System.Text.Json;
using Cinema.Api.DTOs;

namespace Cinema.Api.Services;

public sealed class TmdbClient(HttpClient httpClient) : ITmdbClient
{
    private readonly HttpClient _httpClient = httpClient;

    private static readonly JsonSerializerOptions JsonSerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    public async Task<TmdbResult<TmdbMovieListResponse>> GetNowPlaying(int page, CancellationToken ct)
    {
        return await Get<TmdbMovieListResponse>($"movie/now_playing?region=GB&page={page}", ct);
    }

    public async Task<TmdbResult<TmdbMovieListResponse>> GetUpcoming(int page, CancellationToken ct)
    {
        return await Get<TmdbMovieListResponse>($"movie/upcoming?region=GB&page={page}", ct);
    }

    public async Task<TmdbResult<TmdbMovieDetailsResponse>> GetMovieDetails(int tmdbId, CancellationToken ct)
    {
        return await Get<TmdbMovieDetailsResponse>($"movie/{tmdbId}?append_to_response=release_dates", ct);
    }

    private async Task<TmdbResult<T>> Get<T>(string relativeUri, CancellationToken ct) where T : class
    {
        using var response = await _httpClient.GetAsync(relativeUri, ct);

        TmdbStatus? errorStatus = response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => TmdbStatus.Unauthorized,
            HttpStatusCode.NotFound => TmdbStatus.NotFound,
            HttpStatusCode.TooManyRequests => TmdbStatus.RateLimited,
            _ => null
        };

        var retryAfter = errorStatus is TmdbStatus.RateLimited ? response.Headers.RetryAfter?.Delta : null;

        if (errorStatus is not null) return TmdbResult<T>.Fail(errorStatus.Value, retryAfter);

        response.EnsureSuccessStatusCode();

        var data = await response.Content.ReadFromJsonAsync<T>(JsonSerializerOptions, ct)
                   ?? throw new InvalidOperationException("TMDB returned an empty response body.");

        return TmdbResult<T>.Ok(data);
    }
}
