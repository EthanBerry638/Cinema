using Cinema.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cinema.Api.Data.Configurations;

public sealed class TripConfiguration : IEntityTypeConfiguration<Trip>
{
    public void Configure(EntityTypeBuilder<Trip> builder)
    {
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(t => t.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<Movie>()
            .WithMany()
            .HasForeignKey(t => t.MovieId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasKey(t => t.Id);
        builder.HasIndex(t => new { t.UserId, t.WatchedAt, t.CreatedAt, t.Id })
            .IsDescending(false, true, true, true);
        builder.ToTable(t => t
            .HasCheckConstraint("CK_Trip_PricePaid", "\"PricePaid\" >= 0"));
        builder.Property(t => t.WatchedAt).IsRequired();
        builder.Property(t => t.CinemaName).IsRequired().HasMaxLength(Trip.CinemaNameMaxLength);
        builder.Property(t => t.Format).HasConversion<string>().IsRequired();
        builder.Property(t => t.PricePaid).HasPrecision(Trip.PricePaidPrecision, Trip.PricePaidScale);
        builder.Property(t => t.Notes).HasMaxLength(Trip.NotesMaxLength);
        builder.Property(t => t.CreatedAt).IsRequired();
    }
}
