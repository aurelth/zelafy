using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zelafy.Marketplace.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddReviewerAndNotices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "reviewed_by",
                schema: "marketplace",
                table: "professional_profiles",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "verification_notices",
                schema: "marketplace",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    attempts = table.Column<int>(type: "integer", nullable: false),
                    last_attempt_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    gave_up_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_verification_notices", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_verification_notices_created_at",
                schema: "marketplace",
                table: "verification_notices",
                column: "created_at",
                filter: "sent_at IS NULL AND gave_up_at IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "verification_notices",
                schema: "marketplace");

            migrationBuilder.DropColumn(
                name: "reviewed_by",
                schema: "marketplace",
                table: "professional_profiles");
        }
    }
}
