using Cinema.Api.Data;
using Cinema.Api.DTOs;
using Cinema.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Cinema.Api.Repositories;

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
            query = query
                .Where(tm => tm.t.WatchedAt <= after.WatchedAt)
                .Where(tm =>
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

    public async Task<TripSummary?> GetTrip(Guid userId, Guid tripId, CancellationToken ct)
    {
        return await _db.Trips
            .Where(t => t.UserId == userId && t.Id == tripId)
            .Join(
                _db.Movies,
                t => t.MovieId,
                m => m.Id,
                (t, m) => new { t, m })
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
            .FirstOrDefaultAsync(ct);
    }

    public async Task<TripSummary?> UpdateTrip(Trip trip, CancellationToken ct)
    {
        var tripToUpdate = await _db.Trips
            .FirstOrDefaultAsync(t => t.UserId == trip.UserId && t.Id == trip.Id, ct);

        if (tripToUpdate is null) return null;

        var movie = await _db.Movies
            .Where(m => m.Id == trip.MovieId)
            .Select(m => new { m.Title, m.PosterPath })
            .FirstOrDefaultAsync(ct);

        if (movie is null) return null;

        tripToUpdate.MovieId = trip.MovieId;
        tripToUpdate.CinemaName = trip.CinemaName;
        tripToUpdate.Format = trip.Format;
        tripToUpdate.WatchedAt = trip.WatchedAt;
        tripToUpdate.PricePaid = trip.PricePaid;
        tripToUpdate.Notes = trip.Notes;
        await _db.SaveChangesAsync(ct);

        return new TripSummary(
            tripToUpdate.Id,
            tripToUpdate.MovieId,
            movie.Title,
            movie.PosterPath,
            tripToUpdate.WatchedAt,
            tripToUpdate.CinemaName,
            tripToUpdate.Format,
            tripToUpdate.PricePaid,
            tripToUpdate.Notes,
            tripToUpdate.CreatedAt);
    }

    public async Task<TripSummary?> CreateTrip(Trip trip, CancellationToken ct)
    {
        var movie = await _db.Movies
            .Where(m => m.Id == trip.MovieId)
            .Select(m => new { m.Title, m.PosterPath })
            .FirstOrDefaultAsync(ct);

        if (movie is null) return null;

        _db.Trips.Add(trip);
        await _db.SaveChangesAsync(ct);

        return new TripSummary(
            trip.Id,
            trip.MovieId,
            movie.Title,
            movie.PosterPath,
            trip.WatchedAt,
            trip.CinemaName,
            trip.Format,
            trip.PricePaid,
            trip.Notes,
            trip.CreatedAt);
    }

    public async Task<bool> DeleteTrip(Guid userId, Guid tripId, CancellationToken ct)
    {
        var deleteCount = await _db.Trips
            .Where(t => t.Id == tripId && t.UserId == userId)
            .ExecuteDeleteAsync(ct);

        return deleteCount > 0;
    }
}
