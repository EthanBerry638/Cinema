using Cinema.Api.Settings;
using Microsoft.Extensions.Options;

namespace Cinema.Api.Workers;

public sealed class NowPlayingSyncWorker(
    IServiceScopeFactory serviceScopeFactory,
    IOptions<TmdbSyncSettings> syncSettings,
    TimeProvider timeProvider,
    ILogger<NowPlayingSyncWorker> logger) : BackgroundService
{
    private readonly IServiceScopeFactory _serviceScopeFactory = serviceScopeFactory;
    private readonly TmdbSyncSettings _syncSettings = syncSettings.Value;
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly ILogger<NowPlayingSyncWorker> _logger = logger;

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        throw new NotImplementedException();
    }
}
