using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BillingManagementSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class migration_sebin_20 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "LocalPurchaseInvoicePrefix",
                table: "InvoiceSettings",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LocalPurchaseLastNumber",
                table: "InvoiceSettings",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "PurchaseLastNumber",
                table: "InvoiceSettings",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "PurchasePrefix",
                table: "InvoiceSettings",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LocalPurchaseInvoicePrefix",
                table: "InvoiceSettings");

            migrationBuilder.DropColumn(
                name: "LocalPurchaseLastNumber",
                table: "InvoiceSettings");

            migrationBuilder.DropColumn(
                name: "PurchaseLastNumber",
                table: "InvoiceSettings");

            migrationBuilder.DropColumn(
                name: "PurchasePrefix",
                table: "InvoiceSettings");
        }
    }
}
