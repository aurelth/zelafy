using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zelafy.Marketplace.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddVerification : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "review_note",
                schema: "marketplace",
                table: "professional_profiles",
                type: "character varying(300)",
                maxLength: 300,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "reviewed_at",
                schema: "marketplace",
                table: "professional_profiles",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "status",
                schema: "marketplace",
                table: "professional_profiles",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                // Quem já tinha perfil antes dos documentos começa com a verificação aberta (faltam os documentos).
                defaultValue: "Incomplete");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "submitted_at",
                schema: "marketplace",
                table: "professional_profiles",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "discarded_documents",
                schema: "marketplace",
                columns: table => new
                {
                    storage_key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    discarded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_discarded_documents", x => x.storage_key);
                });

            migrationBuilder.CreateTable(
                name: "verification_documents",
                schema: "marketplace",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    storage_key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    content_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    file_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    uploaded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_verification_documents", x => new { x.user_id, x.type });
                });

            migrationBuilder.CreateIndex(
                name: "ix_discarded_documents_discarded_at",
                schema: "marketplace",
                table: "discarded_documents",
                column: "discarded_at");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "discarded_documents",
                schema: "marketplace");

            migrationBuilder.DropTable(
                name: "verification_documents",
                schema: "marketplace");

            migrationBuilder.DropColumn(
                name: "review_note",
                schema: "marketplace",
                table: "professional_profiles");

            migrationBuilder.DropColumn(
                name: "reviewed_at",
                schema: "marketplace",
                table: "professional_profiles");

            migrationBuilder.DropColumn(
                name: "status",
                schema: "marketplace",
                table: "professional_profiles");

            migrationBuilder.DropColumn(
                name: "submitted_at",
                schema: "marketplace",
                table: "professional_profiles");
        }
    }
}
