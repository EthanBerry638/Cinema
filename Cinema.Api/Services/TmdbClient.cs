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
        using var tmdbResponse = await _httpClient.GetAsync($"movie/now_playing?region=GB&page={page}", ct);

        if (!tmdbResponse.IsSuccessStatusCode)
        {
            var responseCode = tmdbResponse.StatusCode switch
            {
                HttpStatusCode.Unauthorized => TmdbStatus.Unauthorized,
                HttpStatusCode.NotFound => TmdbStatus.NotFound,
                HttpStatusCode.TooManyRequests => TmdbStatus.RateLimited,
                _ => throw new HttpRequestException()
            };

            return TmdbResult<TmdbMovieListResponse>.Fail(responseCode);
        }

        var json = await tmdbResponse.Content
            .ReadFromJsonAsync<TmdbMovieListResponse>(JsonSerializerOptions, ct) ?? throw new InvalidOperationException();
        
        return TmdbResult<TmdbMovieListResponse>.Ok(json);
    }

    public async Task<TmdbResult<TmdbMovieListResponse>> GetUpcoming(int page, CancellationToken ct)
    {
        throw new NotImplementedException();
    }

    public async Task<TmdbResult<TmdbMovieDetailsResponse>> GetMovieDetails(int tmdbId, CancellationToken ct)
    {
        throw new NotImplementedException();
    }
}
