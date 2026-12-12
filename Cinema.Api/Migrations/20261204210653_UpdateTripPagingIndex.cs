using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cinema.Api.Migrations
{
    /// <inheritdoc />
    public partial class UpdateTripPagingIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Trips_UserId_WatchedAt",
                table: "Trips");

            migrationBuilder.CreateIndex(
                name: "IX_Trips_UserId_WatchedAt_CreatedAt_Id",
                table: "Trips",
                columns: new[] { "UserId", "WatchedAt", "CreatedAt", "Id" },
                descending: new[] { false, true, true, true });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Trips_UserId_WatchedAt_CreatedAt_Id",
                table: "Trips");

            migrationBuilder.CreateIndex(
                name: "IX_Trips_UserId_WatchedAt",
                table: "Trips",
                columns: new[] { "UserId", "WatchedAt" });
        }
    }
}
