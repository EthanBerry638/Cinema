using Cinema.Api.Settings;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cinema.Api.Tests.IntegrationTests;

public sealed class SettingsValidationTests(PostgresFixture fixture)
{
    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("notavalidurl")]
    public void Startup_ShouldThrow_WhenPosterBaseUrlIsInvalid(string? url)
    {
        using var baseFactory = new CinemaApiFactory(fixture);
        using var factory = baseFactory.WithWebHostBuilder(b =>
            b.ConfigureTestServices(s =>
                s.Configure<TmdbSettings>(o => o.PosterBaseUrl = url!)));

        Assert.Throws<OptionsValidationException>(() => factory.CreateClient());
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("notavalidurl")]
    public void Startup_ShouldThrow_WhenApiBaseUrlIsInvalid(string? url)
    {
        using var baseFactory = new CinemaApiFactory(fixture);
        using var factory = baseFactory.WithWebHostBuilder(b =>
            b.ConfigureTestServices(s =>
                s.Configure<TmdbSettings>(o => o.ApiBaseUrl = url!)));

        Assert.Throws<OptionsValidationException>(() => factory.CreateClient());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Startup_ShouldThrow_WhenReadAccessTokenIsInvalid(string? token)
    {
        using var baseFactory = new CinemaApiFactory(fixture);
        using var factory = baseFactory.WithWebHostBuilder(b =>
            b.ConfigureTestServices(s =>
                s.Configure<TmdbSettings>(o => o.ReadAccessToken = token!)));

        Assert.Throws<OptionsValidationException>(() => factory.CreateClient());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Startup_ShouldThrow_WhenTripRateLimitPermitLimitIsInvalid(int permitLimit)
    {
        using var baseFactory = new CinemaApiFactory(fixture);
        using var factory = baseFactory.WithWebHostBuilder(b =>
            b.ConfigureTestServices(s =>
                s.Configure<TripRateLimitSettings>(o => o.PermitLimit = permitLimit)));

        Assert.Throws<OptionsValidationException>(() => factory.CreateClient());
    }

    [Theory]
    [InlineData("00:00:00")]
    [InlineData("-00:00:01")]
    [InlineData("1.00:00:01")]
    public void Startup_ShouldThrow_WhenTripRateLimitWindowIsInvalid(string window)
    {
        using var baseFactory = new CinemaApiFactory(fixture);
        using var factory = baseFactory.WithWebHostBuilder(b =>
            b.ConfigureTestServices(s =>
                s.Configure<TripRateLimitSettings>(o => o.Window = TimeSpan.Parse(window))));

        Assert.Throws<OptionsValidationException>(() => factory.CreateClient());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Startup_ShouldThrow_WhenTripRateLimitSegmentsPerWindowIsInvalid(int segmentsPerWindow)
    {
        using var baseFactory = new CinemaApiFactory(fixture);
        using var factory = baseFactory.WithWebHostBuilder(b =>
            b.ConfigureTestServices(s =>
                s.Configure<TripRateLimitSettings>(o => o.SegmentsPerWindow = segmentsPerWindow)));

        Assert.Throws<OptionsValidationException>(() => factory.CreateClient());
    }

    [Theory]
    [InlineData("-00:00:01")]
    [InlineData("01:00:01")]
    public void Startup_ShouldThrow_WhenTmdbSyncStartupDelayIsInvalid(string startupDelay)
    {
        using var baseFactory = new CinemaApiFactory(fixture);
        using var factory = baseFactory.WithWebHostBuilder(b =>
            b.ConfigureTestServices(s =>
                s.Configure<TmdbSyncSettings>(o => o.StartupDelay = TimeSpan.Parse(startupDelay))));

        Assert.Throws<OptionsValidationException>(() => factory.CreateClient());
    }

    [Theory]
    [InlineData("00:00:00")]
    [InlineData("-00:00:01")]
    [InlineData("7.00:00:01")]
    public void Startup_ShouldThrow_WhenTmdbSyncNowPlayingIntervalIsInvalid(string interval)
    {
        using var baseFactory = new CinemaApiFactory(fixture);
        using var factory = baseFactory.WithWebHostBuilder(b =>
            b.ConfigureTestServices(s =>
                s.Configure<TmdbSyncSettings>(o => o.NowPlayingInterval = TimeSpan.Parse(interval))));

        Assert.Throws<OptionsValidationException>(() => factory.CreateClient());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(501)]
    public void Startup_ShouldThrow_WhenTmdbSyncMaxPagesIsInvalid(int maxPages)
    {
        using var baseFactory = new CinemaApiFactory(fixture);
        using var factory = baseFactory.WithWebHostBuilder(b =>
            b.ConfigureTestServices(s =>
                s.Configure<TmdbSyncSettings>(o => o.MaxPages = maxPages)));

        Assert.Throws<OptionsValidationException>(() => factory.CreateClient());
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(11)]
    public void Startup_ShouldThrow_WhenTmdbSyncMaxRateLimitRetriesIsInvalid(int maxRetries)
    {
        using var baseFactory = new CinemaApiFactory(fixture);
        using var factory = baseFactory.WithWebHostBuilder(b =>
            b.ConfigureTestServices(s =>
                s.Configure<TmdbSyncSettings>(o => o.MaxRateLimitRetries = maxRetries)));

        Assert.Throws<OptionsValidationException>(() => factory.CreateClient());
    }

    [Theory]
    [InlineData("00:00:00")]
    [InlineData("-00:00:01")]
    [InlineData("00:05:01")]
    public void Startup_ShouldThrow_WhenTmdbSyncDefaultRetryAfterIsInvalid(string retryAfter)
    {
        using var baseFactory = new CinemaApiFactory(fixture);
        using var factory = baseFactory.WithWebHostBuilder(b =>
            b.ConfigureTestServices(s =>
                s.Configure<TmdbSyncSettings>(o => o.DefaultRetryAfter = TimeSpan.Parse(retryAfter))));

        Assert.Throws<OptionsValidationException>(() => factory.CreateClient());
    }

    [Theory]
    [InlineData("00:00:00")]
    [InlineData("-00:00:01")]
    [InlineData("00:10:01")]
    public void Startup_ShouldThrow_WhenTmdbSyncMaxRetryAfterIsInvalid(string retryAfter)
    {
        using var baseFactory = new CinemaApiFactory(fixture);
        using var factory = baseFactory.WithWebHostBuilder(b =>
            b.ConfigureTestServices(s =>
                s.Configure<TmdbSyncSettings>(o => o.MaxRetryAfter = TimeSpan.Parse(retryAfter))));

        Assert.Throws<OptionsValidationException>(() => factory.CreateClient());
    }
}
