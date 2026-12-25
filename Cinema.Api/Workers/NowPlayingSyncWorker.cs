using Cinema.Api.Services;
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

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_syncSettings.Enabled) return;

        try
        {
            await Task.Delay(_syncSettings.StartupDelay, _timeProvider, stoppingToken);

            using var timer = new PeriodicTimer(_syncSettings.NowPlayingInterval, _timeProvider);
            do
            {
                await RunOnce(stoppingToken);
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Graceful shutdown
        }
    }

    private async Task RunOnce(CancellationToken ct)
    {
        try
        {
            using var scope = _serviceScopeFactory.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<TmdbSyncService>();
            await service.SyncNowPlaying(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Sync now playing failed run, will retry on next tick.");
        }
    }
}
