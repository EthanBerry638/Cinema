using System.ComponentModel.DataAnnotations;

namespace Cinema.Api.Settings;

public sealed class TripRateLimitSettings
{
    public const string SectionName = "TripRateLimit";
    public const string PolicyName = "trips";

    [Range(1, int.MaxValue)]
    public int PermitLimit { get; set; }

    [Range(typeof(TimeSpan), "00:00:01", "1.00:00:00")]
    public TimeSpan Window { get; set; }

    [Range(1, int.MaxValue)]
    public int SegmentsPerWindow { get; set; }
}
