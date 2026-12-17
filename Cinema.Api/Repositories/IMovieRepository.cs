using Cinema.Api.Models;

namespace Cinema.Api.Repositories;

public interface IMovieRepository
{
    Task<int> UpsertSummary(IReadOnlyList<Movie> movies, CancellationToken ct);
}
