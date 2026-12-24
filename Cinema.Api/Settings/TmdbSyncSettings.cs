using System.ComponentModel.DataAnnotations;

namespace Cinema.Api.Settings;

public sealed class TmdbSyncSettings
{
    public const string SectionName = "TmdbSync";

    public bool Enabled { get; set; }

    [Range(typeof(TimeSpan), "00:00:00", "01:00:00")]
    public TimeSpan StartupDelay { get; set; }

    [Range(typeof(TimeSpan), "00:00:01", "7.00:00:00")]
    public TimeSpan NowPlayingInterval { get; set; }

    [Range(1, 500)]
    public int MaxPages { get; set; }

    [Range(0, 10)]
    public int MaxRateLimitRetries { get; set; }

    [Range(typeof(TimeSpan), "00:00:01", "00:05:00")]
    public TimeSpan DefaultRetryAfter { get; set; }

    [Range(typeof(TimeSpan), "00:00:01", "00:10:00")]
    public TimeSpan MaxRetryAfter { get; set; }
}
