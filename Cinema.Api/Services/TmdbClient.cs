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
        throw new NotImplementedException();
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
