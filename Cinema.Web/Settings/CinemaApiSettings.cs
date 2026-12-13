using System.ComponentModel.DataAnnotations;

namespace Cinema.Web.Settings;

public sealed class CinemaApiSettings
{
    public const string SectionName = "CinemaApi";

    [Required]
    [Url]
    public string BaseUrl { get; set; } = string.Empty;
}
