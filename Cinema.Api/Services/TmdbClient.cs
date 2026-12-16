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
        using var response = await _httpClient.GetAsync($"movie/now_playing?region=GB&page={page}", ct);

        TmdbStatus? errorStatus = response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => TmdbStatus.Unauthorized,
            HttpStatusCode.NotFound => TmdbStatus.NotFound,
            HttpStatusCode.TooManyRequests => TmdbStatus.RateLimited,
            _ => null
        };

        if (errorStatus is not null) return TmdbResult<TmdbMovieListResponse>.Fail(errorStatus.Value);

        response.EnsureSuccessStatusCode();

        var data = await response.Content.ReadFromJsonAsync<TmdbMovieListResponse>(JsonSerializerOptions, ct)
                   ?? throw new InvalidOperationException("TMDB returned an empty response body.");

        return TmdbResult<TmdbMovieListResponse>.Ok(data);
    }

    public async Task<TmdbResult<TmdbMovieListResponse>> GetUpcoming(int page, CancellationToken ct)
    {
        using var response = await _httpClient.GetAsync($"movie/upcoming?region=GB&page={page}", ct);

        TmdbStatus? errorStatus = response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => TmdbStatus.Unauthorized,
            HttpStatusCode.NotFound => TmdbStatus.NotFound,
            HttpStatusCode.TooManyRequests => TmdbStatus.RateLimited,
            _ => null
        };

        if (errorStatus is not null) return TmdbResult<TmdbMovieListResponse>.Fail(errorStatus.Value);

        response.EnsureSuccessStatusCode();

        var data = await response.Content.ReadFromJsonAsync<TmdbMovieListResponse>(JsonSerializerOptions, ct)
                   ?? throw new InvalidOperationException("TMDB returned an empty response body.");

        return TmdbResult<TmdbMovieListResponse>.Ok(data);
    }

    public async Task<TmdbResult<TmdbMovieDetailsResponse>> GetMovieDetails(int tmdbId, CancellationToken ct)
    {
        throw new NotImplementedException();
    }
}
