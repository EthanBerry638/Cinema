using System.Text.Json;
using Cinema.Api.DTOs;

namespace Cinema.Api.Services;

public sealed class TmdbClient(HttpClient httpClient) : ITmdbClient
{
    private readonly HttpClient _httpClient = httpClient;

    private readonly JsonSerializerOptions _jsonSerializerOptions = new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    public async Task<TmdbMovieListResponse> GetNowPlaying(int page, CancellationToken ct)
    {
        throw new NotImplementedException();
    }

    public async Task<TmdbMovieListResponse> GetUpcoming(int page, CancellationToken ct)
    {
        throw new NotImplementedException();
    }

    public async Task<TmdbMovieDetailsResponse?> GetMovieDetails(int tmdbId, CancellationToken ct)
    {
        throw new NotImplementedException();
    }
}
