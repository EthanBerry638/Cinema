using Cinema.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

namespace Cinema.Api.Data.Configurations;

public sealed class MovieConfiguration : IEntityTypeConfiguration<Movie>
{
    public void Configure(EntityTypeBuilder<Movie> builder)
    {
        builder.HasKey(m => m.Id);
        builder.HasIndex(m => m.TmdbId).IsUnique();
        builder.HasIndex(m => new { m.Title, m.ReleaseDateUk, m.Id })
            .IsDescending(false, true, true)
            .HasNullSortOrder(
                NullSortOrder.Unspecified,
                NullSortOrder.NullsLast,
                NullSortOrder.Unspecified);
        builder.Property(m => m.Title).IsRequired().HasMaxLength(300);
        builder.Property(m => m.PosterPath).HasMaxLength(200);
        builder.Property(m => m.TmdbVoteAverage).HasPrecision(3, 1);
        builder.Property(m => m.CreatedAt).IsRequired();
    }
}
