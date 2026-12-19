using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BillingManagementSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class migration_abin_40 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Attendance",
                table: "QuickActionSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "AttendanceReport",
                table: "QuickActionSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "AttendanceUserInfo",
                table: "QuickActionSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "CakeOrderCalendar",
                table: "QuickActionSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "LaundryHistory",
                table: "QuickActionSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "LaundryOrder",
                table: "QuickActionSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "LaundryPricelist",
                table: "QuickActionSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "LaundryStatus",
                table: "QuickActionSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "OrdersInfo",
                table: "QuickActionSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "RentalHistory",
                table: "QuickActionSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "RentalOverview",
                table: "QuickActionSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "RentalReturn",
                table: "QuickActionSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "RentalSales",
                table: "QuickActionSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "SaloonAppointments",
                table: "QuickActionSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "SaloonCalender",
                table: "QuickActionSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "SaloonChannels",
                table: "QuickActionSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ServiceRegister",
                table: "QuickActionSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ServiceRegisterEntries",
                table: "QuickActionSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ServiceRegisterTemplates",
                table: "QuickActionSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "TakecakeOrder",
                table: "QuickActionSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Attendance",
                table: "QuickActionSettings");

            migrationBuilder.DropColumn(
                name: "AttendanceReport",
                table: "QuickActionSettings");

            migrationBuilder.DropColumn(
                name: "AttendanceUserInfo",
                table: "QuickActionSettings");

            migrationBuilder.DropColumn(
                name: "CakeOrderCalendar",
                table: "QuickActionSettings");

            migrationBuilder.DropColumn(
                name: "LaundryHistory",
                table: "QuickActionSettings");

            migrationBuilder.DropColumn(
                name: "LaundryOrder",
                table: "QuickActionSettings");

            migrationBuilder.DropColumn(
                name: "LaundryPricelist",
                table: "QuickActionSettings");

            migrationBuilder.DropColumn(
                name: "LaundryStatus",
                table: "QuickActionSettings");

            migrationBuilder.DropColumn(
                name: "OrdersInfo",
                table: "QuickActionSettings");

            migrationBuilder.DropColumn(
                name: "RentalHistory",
                table: "QuickActionSettings");

            migrationBuilder.DropColumn(
                name: "RentalOverview",
                table: "QuickActionSettings");

            migrationBuilder.DropColumn(
                name: "RentalReturn",
                table: "QuickActionSettings");

            migrationBuilder.DropColumn(
                name: "RentalSales",
                table: "QuickActionSettings");

            migrationBuilder.DropColumn(
                name: "SaloonAppointments",
                table: "QuickActionSettings");

            migrationBuilder.DropColumn(
                name: "SaloonCalender",
                table: "QuickActionSettings");

            migrationBuilder.DropColumn(
                name: "SaloonChannels",
                table: "QuickActionSettings");

            migrationBuilder.DropColumn(
                name: "ServiceRegister",
                table: "QuickActionSettings");

            migrationBuilder.DropColumn(
                name: "ServiceRegisterEntries",
                table: "QuickActionSettings");

            migrationBuilder.DropColumn(
                name: "ServiceRegisterTemplates",
                table: "QuickActionSettings");

            migrationBuilder.DropColumn(
                name: "TakecakeOrder",
                table: "QuickActionSettings");
        }
    }
}
