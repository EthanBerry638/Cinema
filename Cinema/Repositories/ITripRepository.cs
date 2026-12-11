using Cinema.DTOs;

namespace Cinema.Repositories;

public interface ITripRepository
{
    Task<List<TripSummary>> MyTrips(Guid userId, int limit, TripCursor? after, CancellationToken ct);
    Task<bool> DeleteTrip(Guid userId, Guid tripId, CancellationToken ct);
}
