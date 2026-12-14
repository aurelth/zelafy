using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zelafy.Identity.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSmsCapacityIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "ix_login_challenges_created_at",
                schema: "identity",
                table: "login_challenges",
                column: "created_at");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_login_challenges_created_at",
                schema: "identity",
                table: "login_challenges");
        }
    }
}
