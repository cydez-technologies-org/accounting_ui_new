using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BillingManagementSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Add_BuyerOrder_Fulfilment_Tax : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DeliveryAreaId",
                table: "BuyerOrders",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeliveryMethod",
                table: "BuyerOrders",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeliveryTimeText",
                table: "BuyerOrders",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Fulfilment",
                table: "BuyerOrders",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Delivery"); // existing orders were all deliveries

            migrationBuilder.AddColumn<decimal>(
                name: "TaxAmount",
                table: "BuyerOrders",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "TaxIncludedAmount",
                table: "BuyerOrders",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<bool>(
                name: "TaxInclusive",
                table: "BuyerOrderItems",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "TaxPercent",
                table: "BuyerOrderItems",
                type: "decimal(5,2)",
                nullable: false,
                defaultValue: 0m);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DeliveryAreaId",
                table: "BuyerOrders");

            migrationBuilder.DropColumn(
                name: "DeliveryMethod",
                table: "BuyerOrders");

            migrationBuilder.DropColumn(
                name: "DeliveryTimeText",
                table: "BuyerOrders");

            migrationBuilder.DropColumn(
                name: "Fulfilment",
                table: "BuyerOrders");

            migrationBuilder.DropColumn(
                name: "TaxAmount",
                table: "BuyerOrders");

            migrationBuilder.DropColumn(
                name: "TaxIncludedAmount",
                table: "BuyerOrders");

            migrationBuilder.DropColumn(
                name: "TaxInclusive",
                table: "BuyerOrderItems");

            migrationBuilder.DropColumn(
                name: "TaxPercent",
                table: "BuyerOrderItems");
        }
    }
}
