using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartBakery.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddModelVersionMetrics : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "mae",
                table: "model_versions",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "r2",
                table: "model_versions",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "rmse",
                table: "model_versions",
                type: "double precision",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "mae",
                table: "model_versions");

            migrationBuilder.DropColumn(
                name: "r2",
                table: "model_versions");

            migrationBuilder.DropColumn(
                name: "rmse",
                table: "model_versions");
        }
    }
}
