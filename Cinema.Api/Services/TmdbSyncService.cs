using Cinema.Api.Repositories;
using Cinema.Api.Settings;
using Microsoft.Extensions.Options;

namespace Cinema.Api.Services;

public sealed class TmdbSyncService (
    ITmdbClient tmdbClient,
    IMovieRepository movieRepository,
    IOptions<TmdbSyncSettings> syncSettings,
    TimeProvider timeProvider,
    ILogger<TmdbSyncService> logger)
{
    private readonly ITmdbClient _tmdbClient = tmdbClient;
    private readonly IMovieRepository _movieRepository = movieRepository;
    private readonly IOptions<TmdbSyncSettings> _syncSettings = syncSettings;
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly ILogger _logger = logger;

    public async Task SyncNowPlaying(CancellationToken ct)
    {
        throw new NotImplementedException();
    }
}
