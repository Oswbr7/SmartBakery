using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartBakery.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPromotionsAndPriceHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "promotion_id",
                table: "sales",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "product_price_history",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    old_price = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    new_price = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    changed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_product_price_history", x => x.id);
                    table.ForeignKey(
                        name: "fk_product_price_history_products_product_id",
                        column: x => x.product_id,
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_sales_promotion_id",
                table: "sales",
                column: "promotion_id");

            migrationBuilder.CreateIndex(
                name: "ix_product_price_history_product_id_changed_at",
                table: "product_price_history",
                columns: new[] { "product_id", "changed_at" });

            migrationBuilder.AddForeignKey(
                name: "fk_sales_promotions_promotion_id",
                table: "sales",
                column: "promotion_id",
                principalTable: "promotions",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_sales_promotions_promotion_id",
                table: "sales");

            migrationBuilder.DropTable(
                name: "product_price_history");

            migrationBuilder.DropIndex(
                name: "ix_sales_promotion_id",
                table: "sales");

            migrationBuilder.DropColumn(
                name: "promotion_id",
                table: "sales");
        }
    }
}
