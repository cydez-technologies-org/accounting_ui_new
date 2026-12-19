using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BillingManagementSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class migration_sebin_54 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_QuickActionSettings_StoreId",
                table: "QuickActionSettings");

            migrationBuilder.AddColumn<string>(
                name: "UserId",
                table: "QuickActionSettings",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_QuickActionSettings_StoreId_UserId",
                table: "QuickActionSettings",
                columns: new[] { "StoreId", "UserId" },
                unique: true,
                filter: "[StoreId] IS NOT NULL AND [UserId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_QuickActionSettings_StoreId_UserId",
                table: "QuickActionSettings");

            migrationBuilder.DropColumn(
                name: "UserId",
                table: "QuickActionSettings");

            migrationBuilder.CreateIndex(
                name: "IX_QuickActionSettings_StoreId",
                table: "QuickActionSettings",
                column: "StoreId",
                unique: true,
                filter: "[StoreId] IS NOT NULL");
        }
    }
}
