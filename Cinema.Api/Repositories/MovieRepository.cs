using Cinema.Api.Models;

namespace Cinema.Api.Repositories;

public sealed class MovieRepository : IMovieRepository
{
    public async Task<int> UpsertSummary(IReadOnlyList<Movie> movies, CancellationToken ct)
    {
        throw new NotImplementedException();
    }
}
