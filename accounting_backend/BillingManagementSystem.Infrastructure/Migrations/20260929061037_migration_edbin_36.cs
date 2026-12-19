using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BillingManagementSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class migration_edbin_36 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CustomerAssets_Items_ProductId",
                table: "CustomerAssets");

            migrationBuilder.DropIndex(
                name: "IX_CustomerAssets_ProductId",
                table: "CustomerAssets");

            migrationBuilder.AddColumn<string>(
                name: "ProductType",
                table: "CustomerAssets",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ProductType",
                table: "CustomerAssets");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerAssets_ProductId",
                table: "CustomerAssets",
                column: "ProductId");

            migrationBuilder.AddForeignKey(
                name: "FK_CustomerAssets_Items_ProductId",
                table: "CustomerAssets",
                column: "ProductId",
                principalTable: "Items",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
