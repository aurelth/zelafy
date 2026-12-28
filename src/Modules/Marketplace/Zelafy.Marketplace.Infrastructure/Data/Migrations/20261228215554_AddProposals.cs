using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zelafy.Marketplace.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddProposals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "order_id",
                schema: "marketplace",
                table: "notices",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "proposals",
                schema: "marketplace",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    professional_id = table.Column<Guid>(type: "uuid", nullable: false),
                    price_cents = table.Column<int>(type: "integer", nullable: false),
                    includes_material = table.Column<bool>(type: "boolean", nullable: false),
                    details = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    offered_date = table.Column<DateOnly>(type: "date", nullable: false),
                    offered_period = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    withdrawn_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_proposals", x => x.id);
                    table.ForeignKey(
                        name: "fk_proposals_orders_order_id",
                        column: x => x.order_id,
                        principalSchema: "marketplace",
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_orders_service_code_created_at",
                schema: "marketplace",
                table: "orders",
                columns: new[] { "service_code", "created_at" },
                filter: "status = 'Open'");

            migrationBuilder.CreateIndex(
                name: "ix_notices_user_id_created_at",
                schema: "marketplace",
                table: "notices",
                columns: new[] { "user_id", "created_at" },
                filter: "kind = 'NewOrder'");

            migrationBuilder.CreateIndex(
                name: "ix_proposals_order_id_professional_id",
                schema: "marketplace",
                table: "proposals",
                columns: new[] { "order_id", "professional_id" },
                unique: true,
                filter: "status = 'Sent'");

            migrationBuilder.CreateIndex(
                name: "ix_proposals_professional_id_created_at",
                schema: "marketplace",
                table: "proposals",
                columns: new[] { "professional_id", "created_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "proposals",
                schema: "marketplace");

            migrationBuilder.DropIndex(
                name: "ix_orders_service_code_created_at",
                schema: "marketplace",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ix_notices_user_id_created_at",
                schema: "marketplace",
                table: "notices");

            migrationBuilder.DropColumn(
                name: "order_id",
                schema: "marketplace",
                table: "notices");
        }
    }
}
