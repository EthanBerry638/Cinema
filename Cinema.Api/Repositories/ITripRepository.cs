using Cinema.Api.DTOs;
using Cinema.Api.Models;

namespace Cinema.Api.Repositories;

public interface ITripRepository
{
    Task<List<TripSummary>> MyTrips(Guid userId, int limit, TripCursor? after, CancellationToken ct);
    Task<TripSummary?> GetTrip(Guid userId, Guid tripId, CancellationToken ct);
    Task<TripSummary?> UpdateTrip(Trip trip, CancellationToken ct);
    Task<TripSummary?> CreateTrip(Trip trip, CancellationToken ct);
    Task<bool> DeleteTrip(Guid userId, Guid tripId, CancellationToken ct);
}
