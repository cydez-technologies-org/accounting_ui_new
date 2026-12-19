using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BillingManagementSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class migration_abin_74 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "KotGenerateBillShowLogo",
                table: "ReceiptSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "KotSettleBillShowLogo",
                table: "ReceiptSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "RetailBillShowLogo",
                table: "ReceiptSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "KotGenerateBillShowLogo",
                table: "ReceiptSettings");

            migrationBuilder.DropColumn(
                name: "KotSettleBillShowLogo",
                table: "ReceiptSettings");

            migrationBuilder.DropColumn(
                name: "RetailBillShowLogo",
                table: "ReceiptSettings");
        }
    }
}
