using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Padel.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMatchBooking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Matches had no way to be created before this migration (no booking to point at), so the
            // table is empty everywhere. Cleared anyway so the new NOT NULL foreign keys cannot fail.
            migrationBuilder.Sql("DELETE FROM open_matches;");

            migrationBuilder.AddColumn<Guid>(
                name: "booking_id",
                table: "open_matches",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "court_id",
                table: "open_matches",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateIndex(
                name: "ix_open_matches_booking_id",
                table: "open_matches",
                column: "booking_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_open_matches_court_id",
                table: "open_matches",
                column: "court_id");

            migrationBuilder.CreateIndex(
                name: "ix_open_matches_status",
                table: "open_matches",
                column: "status");

            migrationBuilder.AddForeignKey(
                name: "fk_open_matches_bookings_booking_id",
                table: "open_matches",
                column: "booking_id",
                principalTable: "bookings",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_open_matches_courts_court_id",
                table: "open_matches",
                column: "court_id",
                principalTable: "courts",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_open_matches_bookings_booking_id",
                table: "open_matches");

            migrationBuilder.DropForeignKey(
                name: "fk_open_matches_courts_court_id",
                table: "open_matches");

            migrationBuilder.DropIndex(
                name: "ix_open_matches_booking_id",
                table: "open_matches");

            migrationBuilder.DropIndex(
                name: "ix_open_matches_court_id",
                table: "open_matches");

            migrationBuilder.DropIndex(
                name: "ix_open_matches_status",
                table: "open_matches");

            migrationBuilder.DropColumn(
                name: "booking_id",
                table: "open_matches");

            migrationBuilder.DropColumn(
                name: "court_id",
                table: "open_matches");
        }
    }
}
