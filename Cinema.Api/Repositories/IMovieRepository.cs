using Cinema.Api.DTOs;
using Cinema.Api.Models;

namespace Cinema.Api.Repositories;

public interface IMovieRepository
{
    Task<int> UpsertSummary(IReadOnlyList<Movie> movies, CancellationToken ct);
    Task<int> SyncNowPlaying(IReadOnlySet<int> tmdbIds, CancellationToken ct);
    Task<List<MovieSummary>> GetMovies(int limit, MovieCursor? after, string? search, CancellationToken ct);
    Task<MovieDetails?> GetMovie(Guid movieId, CancellationToken ct);
}
