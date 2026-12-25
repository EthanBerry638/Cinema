using Cinema.Api.DTOs;
using Cinema.Api.Repositories;
using Cinema.Api.Services;
using Cinema.Api.Settings;
using Cinema.Api.Tests.Fakes;
using Cinema.Api.Workers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace Cinema.Api.Tests.UnitTests.WorkerTests;

public sealed class NowPlayingSyncWorkerTests
{
    [Fact]
    public async Task NowPlayingSyncWorker_ShouldReturnEarlyWithNoLog_WhenEnabledIsFalse()
    {
        var ct = TestContext.Current.CancellationToken;
        var (worker, provider, mockTmdb, logger) = CreateWorker(
            enabled: false,
            startupDelay: TimeSpan.Zero,
            interval: TimeSpan.FromMilliseconds(10));
        await using var _ = provider;

        await worker.StartAsync(ct);
        if (worker.ExecuteTask is not null) await worker.ExecuteTask.WaitAsync(TimeSpan.FromSeconds(5), ct);
        await worker.StopAsync(ct);

        mockTmdb.Verify(c => c.GetNowPlaying(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
        Assert.DoesNotContain(logger.Entries, e => e.Level >= LogLevel.Warning);
    }

    [Fact]
    public async Task NowPlayingSyncWorker_ShouldExitCleanlyWithoutThrowingOrLogging_WhenTokenCancelled()
    {
        var ct = TestContext.Current.CancellationToken;
        var timeProvider = new SignalingTimeProvider();
        var (worker, provider, mockTmdb, logger) = CreateWorker(
            enabled: true,
            startupDelay: TimeSpan.FromMinutes(1),
            interval: TimeSpan.FromHours(6),
            timeProvider: timeProvider);
        await using var _ = provider;

        await worker.StartAsync(ct);
        await timeProvider.DelayEntered.WaitAsync(TimeSpan.FromSeconds(5), ct);
        await worker.StopAsync(ct);
        await worker.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(5), ct);

        mockTmdb.Verify(c => c.GetNowPlaying(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
        Assert.DoesNotContain(logger.Entries, e => e.Level >= LogLevel.Warning);
    }

    [Theory]
    [InlineData(typeof(InvalidOperationException))]
    [InlineData(typeof(TimeoutException))]
    [InlineData(typeof(IOException))]
    public async Task NowPlayingSyncWorker_ShouldLogErrorWithoutThrowing_WhenAnyExceptionExceptTokenCancelledIsThrown(
        Type exceptionType)
    {
        var ct = TestContext.Current.CancellationToken;
        var (worker, provider, mockTmdb, logger) = CreateWorker(
            enabled: true,
            startupDelay: TimeSpan.Zero,
            interval: TimeSpan.FromMilliseconds(10));
        await using var _ = provider;
        var attempts = 0;
        var secondTickReached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        mockTmdb.Setup(c => c.GetNowPlaying(1, It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                if (Interlocked.Increment(ref attempts) == 1)
                    throw (Exception)Activator.CreateInstance(exceptionType, "Simulated failure")!;

                secondTickReached.TrySetResult();
                return Task.FromResult(TmdbResult<TmdbMovieListResponse>.Ok(
                    new TmdbMovieListResponse(1, 1, [])));
            });

        await worker.StartAsync(ct);
        await secondTickReached.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
        await worker.StopAsync(ct);
        await worker.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(5), ct);

        Assert.Contains(logger.Entries, e => e.Level == LogLevel.Error && e.Exception?.GetType() == exceptionType);
    }

    private static (
        NowPlayingSyncWorker Worker,
        ServiceProvider Provider,
        Mock<ITmdbClient> TmdbClient,
        FakeLogger<NowPlayingSyncWorker> Logger) CreateWorker(
        bool enabled,
        TimeSpan startupDelay,
        TimeSpan interval,
        TimeProvider? timeProvider = null)
    {
        var settings = new TmdbSyncSettings
        {
            Enabled = enabled,
            StartupDelay = startupDelay,
            NowPlayingInterval = interval,
            MaxPages = 20,
            MaxRateLimitRetries = 3,
            DefaultRetryAfter = TimeSpan.FromSeconds(5),
            MaxRetryAfter = TimeSpan.FromMinutes(1)
        };
        var resolvedTimeProvider = timeProvider ?? TimeProvider.System;
        var mockTmdb = new Mock<ITmdbClient>();
        var mockRepo = new Mock<IMovieRepository>();
        var logger = new FakeLogger<NowPlayingSyncWorker>();

        var services = new ServiceCollection();
        services.AddSingleton(mockTmdb.Object);
        services.AddSingleton(mockRepo.Object);
        services.AddSingleton(Options.Create(settings));
        services.AddSingleton(resolvedTimeProvider);
        services.AddSingleton<ILogger<TmdbSyncService>>(NullLogger<TmdbSyncService>.Instance);
        services.AddScoped<TmdbSyncService>();

        var provider = services.BuildServiceProvider();
        var worker = new NowPlayingSyncWorker(
            provider.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(settings),
            resolvedTimeProvider,
            logger);

        return (worker, provider, mockTmdb, logger);
    }

    private sealed class SignalingTimeProvider : TimeProvider
    {
        private readonly TaskCompletionSource _delayEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task DelayEntered => _delayEntered.Task;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            _delayEntered.TrySetResult();
            return NoOpTimer.Instance;
        }

        private sealed class NoOpTimer : ITimer
        {
            public static readonly NoOpTimer Instance = new();

            public bool Change(TimeSpan dueTime, TimeSpan period) => true;

            public void Dispose()
            {
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}
