using Cinema.Api.DTOs;
using Cinema.Api.Repositories;
using Cinema.Api.Settings;
using Microsoft.Extensions.Options;

namespace Cinema.Api.Services;

public sealed class MovieService(IMovieRepository movieRepository, IOptions<TmdbSettings> tmdbSettings)
{
    private readonly IMovieRepository _movieRepository = movieRepository;
    private readonly string _posterBaseUrl = tmdbSettings.Value.PosterBaseUrl;

    public async Task<PagedResponse<MovieSummaryResponse>> GetMovies(
        int limit,
        string? cursor,
        string? search,
        CancellationToken ct)
    {
        throw new NotImplementedException();
    }
}
