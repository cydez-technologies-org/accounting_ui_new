using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BillingManagementSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class migration_edbin_2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DeliveryReceiptPrintCount",
                table: "GeneralSettings",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "DineinAcReceiptPrintCount",
                table: "GeneralSettings",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "DineinReceiptPrintCount",
                table: "GeneralSettings",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "QuickBillReceiptPrintCount",
                table: "GeneralSettings",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TakeawayReceiptPrintCount",
                table: "GeneralSettings",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DeliveryReceiptPrintCount",
                table: "GeneralSettings");

            migrationBuilder.DropColumn(
                name: "DineinAcReceiptPrintCount",
                table: "GeneralSettings");

            migrationBuilder.DropColumn(
                name: "DineinReceiptPrintCount",
                table: "GeneralSettings");

            migrationBuilder.DropColumn(
                name: "QuickBillReceiptPrintCount",
                table: "GeneralSettings");

            migrationBuilder.DropColumn(
                name: "TakeawayReceiptPrintCount",
                table: "GeneralSettings");
        }
    }
}
