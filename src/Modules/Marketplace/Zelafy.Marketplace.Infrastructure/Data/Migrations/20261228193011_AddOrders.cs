using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zelafy.Marketplace.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddOrders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Os avisos deixam de ser só da verificação. Escrito à mão: o gerador apagaria a tabela e criaria outra, vazia.
            migrationBuilder.RenameTable(name: "verification_notices", schema: "marketplace", newName: "notices", newSchema: "marketplace");
            migrationBuilder.RenameIndex(name: "ix_verification_notices_created_at", schema: "marketplace", table: "notices", newName: "ix_notices_created_at");
            migrationBuilder.Sql("ALTER TABLE marketplace.notices RENAME CONSTRAINT pk_verification_notices TO pk_notices");
            migrationBuilder.AddColumn<int>(name: "ibge_code", schema: "marketplace", table: "notices", type: "integer", nullable: true);

            migrationBuilder.CreateTable(
                name: "orders",
                schema: "marketplace",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    client_id = table.Column<Guid>(type: "uuid", nullable: false),
                    category_code = table.Column<string>(type: "character varying(130)", maxLength: 130, nullable: false),
                    category_name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    category_icon = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    service_code = table.Column<string>(type: "character varying(130)", maxLength: 130, nullable: false),
                    service_name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    answers = table.Column<string>(type: "jsonb", nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    cancelled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    city = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    complement = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    ibge_code = table.Column<int>(type: "integer", nullable: false),
                    neighborhood = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    number = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    postal_code = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    state = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    street = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    wanted_date = table.Column<DateOnly>(type: "date", nullable: true),
                    wanted_period = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    timing = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_orders", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "order_photos",
                schema: "marketplace",
                columns: table => new
                {
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false),
                    storage_key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    size_bytes = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_order_photos", x => new { x.order_id, x.position });
                    table.ForeignKey(
                        name: "fk_order_photos_orders_order_id",
                        column: x => x.order_id,
                        principalSchema: "marketplace",
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_orders_client_id_created_at",
                schema: "marketplace",
                table: "orders",
                columns: new[] { "client_id", "created_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "order_photos",
                schema: "marketplace");

            migrationBuilder.DropTable(
                name: "orders",
                schema: "marketplace");

            // Os avisos de cidade não existem na versão anterior, que não saberia o que fazer com eles.
            migrationBuilder.Sql("DELETE FROM marketplace.notices WHERE kind = 'CityOpened'");
            migrationBuilder.DropColumn(name: "ibge_code", schema: "marketplace", table: "notices");
            migrationBuilder.RenameTable(name: "notices", schema: "marketplace", newName: "verification_notices", newSchema: "marketplace");
            migrationBuilder.RenameIndex(name: "ix_notices_created_at", schema: "marketplace", table: "verification_notices", newName: "ix_verification_notices_created_at");
            migrationBuilder.Sql("ALTER TABLE marketplace.verification_notices RENAME CONSTRAINT pk_notices TO pk_verification_notices");
        }
    }
}
