using Cinema.Api.DTOs;
using Cinema.Api.Helpers;
using Cinema.Api.Models;
using Cinema.Api.Repositories;
using Cinema.Api.Settings;
using Microsoft.Extensions.Options;

namespace Cinema.Api.Services;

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
            .Select(ToResponse)
            .ToList();

        if (!hasMore)
            return new PagedResponse<TripSummaryResponse>(items, false, null);

        var last = trips[limit - 1];
        var nextCursor = CursorCodec.EncodeTrip(new TripCursor(last.WatchedAt, last.CreatedAt, last.Id));
        return new PagedResponse<TripSummaryResponse>(items, true, nextCursor);
    }

    public async Task<TripSummaryResponse?> GetTrip(Guid userId, Guid tripId, CancellationToken ct = default)
    {
        var trip = await _tripRepository.GetTrip(userId: userId, tripId: tripId, ct);

        return trip is not null ? ToResponse(trip) : null;
    }

    public async Task<TripSummaryResponse?> UpdateTrip(
        Guid userId,
        Guid tripId,
        UpdateTripRequest request,
        CancellationToken ct = default)
    {
        var trip = new Trip
        {
            Id = tripId,
            UserId = userId,
            MovieId = request.MovieId,
            WatchedAt = request.WatchedAt,
            CinemaName = request.CinemaName,
            Format = request.Format,
            PricePaid = request.PricePaid,
            Notes = request.Notes
        };

        var updated = await _tripRepository.UpdateTrip(trip, ct);

        return updated is not null ? ToResponse(updated) : null;
    }

    public async Task<TripSummaryResponse?> CreateTrip(
        Guid userId,
        CreateTripRequest request,
        CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var trip = new Trip
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            MovieId = request.MovieId,
            WatchedAt = request.WatchedAt ?? now,
            CinemaName = request.CinemaName,
            Format = request.Format,
            PricePaid = request.PricePaid,
            Notes = request.Notes,
            CreatedAt = now
        };

        var created = await _tripRepository.CreateTrip(trip, ct);

        return created is not null ? ToResponse(created) : null;
    }

    public async Task<bool> DeleteTrip(Guid userId, Guid tripId, CancellationToken ct = default)
    {
        return await _tripRepository.DeleteTrip(userId: userId, tripId: tripId, ct);
    }

    private TripSummaryResponse ToResponse(TripSummary trip) =>
        new(
            trip.Id,
            trip.MovieId,
            trip.Title,
            BuildPosterUrl(trip.PosterPath),
            trip.WatchedAt,
            trip.CinemaName,
            trip.Format,
            trip.PricePaid,
            trip.Notes);

    private string? BuildPosterUrl(string? posterPath) =>
        string.IsNullOrWhiteSpace(posterPath)
            ? null
            : $"{_posterBaseUrl}/{posterPath.TrimStart('/')}";
}
