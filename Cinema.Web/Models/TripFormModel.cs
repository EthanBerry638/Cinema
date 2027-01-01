using System.ComponentModel.DataAnnotations;

namespace Cinema.Web.Models;

public sealed class TripFormModel
{
    [Required(ErrorMessage = "Please select a movie.")]
    public Guid? MovieId { get; set; }

    [Required] [StringLength(100)]
    public string CinemaName { get; set; } = string.Empty;

    public Format Format { get; set; }

    public DateTime? WatchedAt { get; set; }

    [Range(0, 9999.99)]
    public decimal? PricePaid { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }
}
