using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BillingManagementSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class migration_sebin_11 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CrmProducts_CrmProductCategories_CategoryId",
                table: "CrmProducts");

            migrationBuilder.AddColumn<int>(
                name: "CrmProductCategoryId",
                table: "CrmProducts",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_CrmProducts_CrmProductCategoryId",
                table: "CrmProducts",
                column: "CrmProductCategoryId");

            migrationBuilder.AddForeignKey(
                name: "FK_CrmProducts_Categories_CategoryId",
                table: "CrmProducts",
                column: "CategoryId",
                principalTable: "Categories",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_CrmProducts_CrmProductCategories_CrmProductCategoryId",
                table: "CrmProducts",
                column: "CrmProductCategoryId",
                principalTable: "CrmProductCategories",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CrmProducts_Categories_CategoryId",
                table: "CrmProducts");

            migrationBuilder.DropForeignKey(
                name: "FK_CrmProducts_CrmProductCategories_CrmProductCategoryId",
                table: "CrmProducts");

            migrationBuilder.DropIndex(
                name: "IX_CrmProducts_CrmProductCategoryId",
                table: "CrmProducts");

            migrationBuilder.DropColumn(
                name: "CrmProductCategoryId",
                table: "CrmProducts");

            migrationBuilder.AddForeignKey(
                name: "FK_CrmProducts_CrmProductCategories_CategoryId",
                table: "CrmProducts",
                column: "CategoryId",
                principalTable: "CrmProductCategories",
                principalColumn: "Id");
        }
    }
}
