using Cinema.Data;
using Cinema.DTOs;
using Cinema.Models;
using Microsoft.EntityFrameworkCore;

namespace Cinema.Repositories;

public sealed class TripRepository(CinemaDbContext db) : ITripRepository
{
    private readonly CinemaDbContext _db = db;

    public async Task<List<TripSummary>> MyTrips(Guid userId, int limit, TripCursor? after, CancellationToken ct)
    {
        var query = _db.Trips
            .Where(t => t.UserId == userId)
            .Join(
                _db.Movies,
                t => t.MovieId,
                m => m.Id,
                (t, m) => new { t, m });

        if (after is not null)
        {
            query = query.Where(tm =>
                tm.t.WatchedAt < after.WatchedAt ||
                (tm.t.WatchedAt == after.WatchedAt && tm.t.CreatedAt < after.CreatedAt) ||
                (tm.t.WatchedAt == after.WatchedAt &&
                    tm.t.CreatedAt == after.CreatedAt &&
                    tm.t.Id.CompareTo(after.TripId) < 0));
        }

        return await query
            .OrderByDescending(tm => tm.t.WatchedAt)
            .ThenByDescending(tm => tm.t.CreatedAt)
            .ThenByDescending(tm => tm.t.Id)
            .Take(limit)
            .Select(tm => new TripSummary(
                tm.t.Id,
                tm.t.MovieId,
                tm.m.Title,
                tm.m.PosterPath,
                tm.t.WatchedAt,
                tm.t.CinemaName,
                tm.t.Format,
                tm.t.PricePaid,
                tm.t.Notes,
                tm.t.CreatedAt))
            .ToListAsync(cancellationToken: ct);
    }

    public async Task<TripSummary?> CreateTrip(Trip trip, CancellationToken ct)
    {
        throw new NotImplementedException();
    }

    public async Task<bool> DeleteTrip(Guid userId, Guid tripId, CancellationToken ct)
    {
        var deleteCount = await _db.Trips
            .Where(t => t.Id == tripId && t.UserId == userId)
            .ExecuteDeleteAsync(ct);

        return deleteCount > 0;
    }
}
