using System.ComponentModel.DataAnnotations;

namespace Cinema.Api.Settings;

public sealed class TmdbSettings
{
    public const string SectionName = "Tmdb";

    [Required]
    [Url]
    public string PosterBaseUrl { get; set; } = string.Empty;
}
