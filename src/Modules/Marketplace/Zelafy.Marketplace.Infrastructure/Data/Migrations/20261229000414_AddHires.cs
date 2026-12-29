using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zelafy.Marketplace.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddHires : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "hires",
                schema: "marketplace",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    proposal_id = table.Column<Guid>(type: "uuid", nullable: false),
                    professional_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount_cents = table.Column<int>(type: "integer", nullable: false),
                    fee_cents = table.Column<int>(type: "integer", nullable: false),
                    method = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    service_date = table.Column<DateOnly>(type: "date", nullable: false),
                    service_period = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    pix_code = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    paid_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    cancelled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    cancelled_by = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    refunded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_hires", x => x.id);
                    table.ForeignKey(
                        name: "fk_hires_orders_order_id",
                        column: x => x.order_id,
                        principalSchema: "marketplace",
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_hires_proposals_proposal_id",
                        column: x => x.proposal_id,
                        principalSchema: "marketplace",
                        principalTable: "proposals",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_hires_current_order",
                schema: "marketplace",
                table: "hires",
                column: "order_id",
                unique: true,
                filter: "status IN ('AwaitingPayment', 'Paid')");

            migrationBuilder.CreateIndex(
                name: "ix_hires_order_id_created_at",
                schema: "marketplace",
                table: "hires",
                columns: new[] { "order_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_hires_professional_id_service_date",
                schema: "marketplace",
                table: "hires",
                columns: new[] { "professional_id", "service_date" });

            migrationBuilder.CreateIndex(
                name: "ix_hires_proposal_id",
                schema: "marketplace",
                table: "hires",
                column: "proposal_id");

            migrationBuilder.CreateIndex(
                name: "ix_hires_unsettled",
                schema: "marketplace",
                table: "hires",
                column: "created_at",
                filter: "status = 'AwaitingPayment' OR (status = 'Cancelled' AND refunded_at IS NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "hires",
                schema: "marketplace");
        }
    }
}
