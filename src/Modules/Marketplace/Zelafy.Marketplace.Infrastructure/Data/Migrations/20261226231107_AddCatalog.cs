using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zelafy.Marketplace.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "served_cities",
                schema: "marketplace",
                columns: table => new
                {
                    code = table.Column<string>(type: "character varying(130)", maxLength: 130, nullable: false),
                    ibge_code = table.Column<int>(type: "integer", nullable: false),
                    name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    state = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_served_cities", x => x.code);
                });

            migrationBuilder.CreateTable(
                name: "service_categories",
                schema: "marketplace",
                columns: table => new
                {
                    code = table.Column<string>(type: "character varying(130)", maxLength: 130, nullable: false),
                    name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    description = table.Column<string>(type: "character varying(140)", maxLength: 140, nullable: false),
                    icon = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_service_categories", x => x.code);
                });

            migrationBuilder.CreateTable(
                name: "catalog_services",
                schema: "marketplace",
                columns: table => new
                {
                    code = table.Column<string>(type: "character varying(130)", maxLength: 130, nullable: false),
                    category_code = table.Column<string>(type: "character varying(130)", maxLength: 130, nullable: false),
                    name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_catalog_services", x => x.code);
                    table.ForeignKey(
                        name: "fk_catalog_services_service_categories_category_code",
                        column: x => x.category_code,
                        principalSchema: "marketplace",
                        principalTable: "service_categories",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "catalog_questions",
                schema: "marketplace",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    service_code = table.Column<string>(type: "character varying(130)", maxLength: 130, nullable: true),
                    position = table.Column<int>(type: "integer", nullable: false),
                    text = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    is_required = table.Column<bool>(type: "boolean", nullable: false),
                    options = table.Column<string[]>(type: "text[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_catalog_questions", x => x.id);
                    table.ForeignKey(
                        name: "fk_catalog_questions_catalog_services_service_code",
                        column: x => x.service_code,
                        principalSchema: "marketplace",
                        principalTable: "catalog_services",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_catalog_questions_service_code",
                schema: "marketplace",
                table: "catalog_questions",
                column: "service_code");

            migrationBuilder.CreateIndex(
                name: "ix_catalog_services_category_code",
                schema: "marketplace",
                table: "catalog_services",
                column: "category_code");

            migrationBuilder.CreateIndex(
                name: "ix_served_cities_ibge_code",
                schema: "marketplace",
                table: "served_cities",
                column: "ibge_code",
                unique: true);

            // As listas que eram fixas no programa viram linhas, e os perfis passam a guardar serviços, não categorias.
            migrationBuilder.Sql(CatalogSeed.Insert);
            migrationBuilder.Sql(CatalogSeed.CategoriesToServices);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(CatalogSeed.ServicesToCategories);

            migrationBuilder.DropTable(
                name: "catalog_questions",
                schema: "marketplace");

            migrationBuilder.DropTable(
                name: "served_cities",
                schema: "marketplace");

            migrationBuilder.DropTable(
                name: "catalog_services",
                schema: "marketplace");

            migrationBuilder.DropTable(
                name: "service_categories",
                schema: "marketplace");
        }
    }
}
