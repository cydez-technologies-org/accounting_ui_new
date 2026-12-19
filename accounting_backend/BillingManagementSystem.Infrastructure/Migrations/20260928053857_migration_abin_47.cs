using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BillingManagementSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class migration_abin_47 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "CheckinAndoutHistory",
                table: "QuickActionSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "GuestCheckin",
                table: "QuickActionSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "OnlineCatalog",
                table: "QuickActionSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "OnlineOrders",
                table: "QuickActionSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "OnlineStore",
                table: "QuickActionSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "Room",
                table: "QuickActionSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "RoomType",
                table: "QuickActionSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CheckinAndoutHistory",
                table: "QuickActionSettings");

            migrationBuilder.DropColumn(
                name: "GuestCheckin",
                table: "QuickActionSettings");

            migrationBuilder.DropColumn(
                name: "OnlineCatalog",
                table: "QuickActionSettings");

            migrationBuilder.DropColumn(
                name: "OnlineOrders",
                table: "QuickActionSettings");

            migrationBuilder.DropColumn(
                name: "OnlineStore",
                table: "QuickActionSettings");

            migrationBuilder.DropColumn(
                name: "Room",
                table: "QuickActionSettings");

            migrationBuilder.DropColumn(
                name: "RoomType",
                table: "QuickActionSettings");
        }
    }
}
