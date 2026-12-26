using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zelafy.Identity.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddProfilePhoto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "photo_id",
                schema: "identity",
                table: "users",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "photo_removed_by_team",
                schema: "identity",
                table: "users",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "discarded_photos",
                schema: "identity",
                columns: table => new
                {
                    storage_key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    discarded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_discarded_photos", x => x.storage_key);
                });

            migrationBuilder.CreateIndex(
                name: "ix_discarded_photos_discarded_at",
                schema: "identity",
                table: "discarded_photos",
                column: "discarded_at");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "discarded_photos",
                schema: "identity");

            migrationBuilder.DropColumn(
                name: "photo_id",
                schema: "identity",
                table: "users");

            migrationBuilder.DropColumn(
                name: "photo_removed_by_team",
                schema: "identity",
                table: "users");
        }
    }
}
