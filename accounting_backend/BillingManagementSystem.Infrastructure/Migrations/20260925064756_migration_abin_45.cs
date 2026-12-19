using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BillingManagementSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class migration_abin_45 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "GridSalesValueInclusive",
                table: "GeneralSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "GridSalesValueInclusive",
                table: "GeneralSettings");
        }
    }
}
