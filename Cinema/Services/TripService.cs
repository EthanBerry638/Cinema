using Cinema.DTOs;
using Cinema.Helpers;
using Cinema.Models;
using Cinema.Repositories;
using Cinema.Settings;
using Microsoft.Extensions.Options;

namespace Cinema.Services;

public sealed class TripService(ITripRepository tripRepository, IOptions<TmdbSettings> tmdbSettings)
{
    private readonly ITripRepository _tripRepository = tripRepository;
    private readonly string _posterBaseUrl = tmdbSettings.Value.PosterBaseUrl;

    public async Task<PagedResponse<TripSummaryResponse>> MyTrips(
        Guid userId,
        int limit,
        string? cursor,
        CancellationToken ct = default)
    {
        CursorCodec.TryDecodeTrip(cursor, out var after);

        var trips = await _tripRepository.MyTrips(userId, limit + 1, after, ct);

        var hasMore = trips.Count > limit;

        var items = trips
            .Take(limit)
            .Select(t => new TripSummaryResponse(
                t.Id,
                t.MovieId,
                t.Title,
                BuildPosterUrl(t.PosterPath),
                t.WatchedAt,
                t.CinemaName,
                t.Format,
                t.PricePaid,
                t.Notes))
            .ToList();

        if (!hasMore)
            return new PagedResponse<TripSummaryResponse>(items, false, null);

        var last = trips[limit - 1];
        var nextCursor = CursorCodec.EncodeTrip(new TripCursor(last.WatchedAt, last.CreatedAt, last.Id));
        return new PagedResponse<TripSummaryResponse>(items, true, nextCursor);
    }

    public async Task<TripSummaryResponse?> CreateTrip(
        Guid userId,
        CreateTripRequest request,
        CancellationToken ct = default)
    {
        var trip = new Trip
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            MovieId = request.MovieId,
            WatchedAt = request.WatchedAt ?? DateTime.UtcNow,
            CinemaName = request.CinemaName,
            Format = request.Format,
            PricePaid = request.PricePaid,
            Notes = request.Notes,
            CreatedAt = DateTime.UtcNow
        };

        var created = await _tripRepository.CreateTrip(trip, ct);

        if (created is null) return null;

        return new TripSummaryResponse(
            created.Id,
            created.MovieId,
            created.Title,
            BuildPosterUrl(created.PosterPath),
            created.WatchedAt,
            created.CinemaName,
            created.Format,
            created.PricePaid,
            created.Notes);
    }

    public async Task<bool> DeleteTrip(Guid userId, Guid tripId, CancellationToken ct = default)
    {
        return await _tripRepository.DeleteTrip(userId: userId, tripId: tripId, ct);
    }

    private string? BuildPosterUrl(string? posterPath) =>
        string.IsNullOrWhiteSpace(posterPath)
            ? null
            : $"{_posterBaseUrl}/{posterPath.TrimStart('/')}";
}
