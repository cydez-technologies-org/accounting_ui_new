using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BillingManagementSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class migration_sebin_43 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ComplaintCode",
                table: "CustomerSupports",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerSupports_StoreId_ComplaintCode",
                table: "CustomerSupports",
                columns: new[] { "StoreId", "ComplaintCode" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CustomerSupports_StoreId_ComplaintCode",
                table: "CustomerSupports");

            migrationBuilder.DropColumn(
                name: "ComplaintCode",
                table: "CustomerSupports");
        }
    }
}
