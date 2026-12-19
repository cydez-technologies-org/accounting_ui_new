using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BillingManagementSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class migration_sebin_58 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ShowBalanceAmount",
                table: "A4Templates",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ShowCurrentBillAmount",
                table: "A4Templates",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ShowOldBalanceAmount",
                table: "A4Templates",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ShowPaidAmount",
                table: "A4Templates",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ShowTotalAmount",
                table: "A4Templates",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ShowBalanceAmount",
                table: "A4Templates");

            migrationBuilder.DropColumn(
                name: "ShowCurrentBillAmount",
                table: "A4Templates");

            migrationBuilder.DropColumn(
                name: "ShowOldBalanceAmount",
                table: "A4Templates");

            migrationBuilder.DropColumn(
                name: "ShowPaidAmount",
                table: "A4Templates");

            migrationBuilder.DropColumn(
                name: "ShowTotalAmount",
                table: "A4Templates");
        }
    }
}
