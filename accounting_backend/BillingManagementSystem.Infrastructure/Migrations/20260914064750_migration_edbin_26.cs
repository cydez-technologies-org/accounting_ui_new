using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BillingManagementSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class migration_edbin_26 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Hour",
                table: "SaloonAppointmentHeaders");

            migrationBuilder.AddColumn<decimal>(
                name: "DurationHours",
                table: "SaloonAppointmentHeaders",
                type: "decimal(5,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "FromTime",
                table: "SaloonAppointmentHeaders",
                type: "nvarchar(5)",
                maxLength: 5,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ToTime",
                table: "SaloonAppointmentHeaders",
                type: "nvarchar(5)",
                maxLength: 5,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DurationHours",
                table: "SaloonAppointmentHeaders");

            migrationBuilder.DropColumn(
                name: "FromTime",
                table: "SaloonAppointmentHeaders");

            migrationBuilder.DropColumn(
                name: "ToTime",
                table: "SaloonAppointmentHeaders");

            migrationBuilder.AddColumn<string>(
                name: "Hour",
                table: "SaloonAppointmentHeaders",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);
        }
    }
}
