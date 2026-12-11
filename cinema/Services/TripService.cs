using cinema.DTOs;
using cinema.Helpers;
using cinema.Repositories;
using cinema.Settings;
using Microsoft.Extensions.Options;

namespace cinema.Services;

public class TripService (ITripRepository tripRepository, IOptions<TmdbSettings> tmdbSettings)
{
    private readonly ITripRepository _tripRepository = tripRepository;
    private readonly string _posterBaseUrl = tmdbSettings.Value.PosterBaseUrl;
    
    public async Task<PagedResponse<TripSummaryResponse>> MyTrips(Guid userId, int limit, string? cursor, CancellationToken ct = default)
    {
        CursorCodec.TryDecodeTrip(cursor, out var after);
        
        var trips = await _tripRepository.MyTrips(userId, limit + 1, after, ct);
        
        var hasMore = trips.Count > limit;
        
        var items = trips.Take(limit)
            .Select(t => new TripSummaryResponse(t.Id, t.MovieId, t.Title, 
                BuildPosterUrl(t.PosterPath), t.WatchedAt, t.CinemaName, t.Format, t.PricePaid, t.Notes))
            .ToList();

        if (!hasMore) return new PagedResponse<TripSummaryResponse>(items, hasMore, null);
        
        var last = trips[limit - 1];
        return new PagedResponse<TripSummaryResponse>(items, hasMore, 
            CursorCodec.EncodeTrip(new TripCursor(last.WatchedAt, last.CreatedAt, last.Id)));
    }

    private string? BuildPosterUrl(string? posterPath) =>
        string.IsNullOrWhiteSpace(posterPath)
            ? null
            : $"{_posterBaseUrl}/{posterPath.TrimStart('/')}";
}