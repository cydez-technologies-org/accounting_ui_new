using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BillingManagementSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Add_TextilePurchaseBarcodeLastNumber : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "TextilePurchaseBarcodeLastNumber",
                table: "InvoiceSettings",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "TextilePurchaseBarcodePrefix",
                table: "InvoiceSettings",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TextilePurchaseBarcodeLastNumber",
                table: "InvoiceSettings");

            migrationBuilder.DropColumn(
                name: "TextilePurchaseBarcodePrefix",
                table: "InvoiceSettings");
        }
    }
}
