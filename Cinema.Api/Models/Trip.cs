namespace Cinema.Api.Models;

public sealed class Trip
{
    public const int CinemaNameMaxLength = 100;
    public const decimal MinPricePaid = 0M;
    public const decimal MaxPricePaid = 9999.99M;
    public const int PricePaidPrecision = 6;
    public const int PricePaidScale = 2;
    public const int NotesMaxLength = 1000;

    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid MovieId { get; set; }
    public DateTime WatchedAt { get; set; } = DateTime.UtcNow;
    public required string CinemaName { get; set; }
    public Format Format { get; set; }
    public decimal? PricePaid { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
