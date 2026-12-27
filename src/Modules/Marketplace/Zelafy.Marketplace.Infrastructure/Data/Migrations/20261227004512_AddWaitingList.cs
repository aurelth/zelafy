using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zelafy.Marketplace.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddWaitingList : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "waiting_list",
                schema: "marketplace",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ibge_code = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_waiting_list", x => new { x.user_id, x.ibge_code });
                });

            migrationBuilder.CreateIndex(
                name: "ix_waiting_list_ibge_code",
                schema: "marketplace",
                table: "waiting_list",
                column: "ibge_code");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "waiting_list",
                schema: "marketplace");
        }
    }
}
