using Cinema.Api.Data;
using Cinema.Api.Models;

namespace Cinema.Api.Repositories;

public sealed class MovieRepository(CinemaDbContext db)  : IMovieRepository
{
    private readonly CinemaDbContext _db = db;

    public async Task<int> UpsertSummary(IReadOnlyList<Movie> movies, CancellationToken ct)
    {
        throw new NotImplementedException();
    }
}
