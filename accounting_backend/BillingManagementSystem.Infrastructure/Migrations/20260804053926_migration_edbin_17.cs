using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BillingManagementSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class migration_edbin_17 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "StaffId",
                table: "SalesHeaders",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesHeaders_StaffId",
                table: "SalesHeaders",
                column: "StaffId");

            migrationBuilder.AddForeignKey(
                name: "FK_SalesHeaders_AspNetUsers_StaffId",
                table: "SalesHeaders",
                column: "StaffId",
                principalTable: "AspNetUsers",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SalesHeaders_AspNetUsers_StaffId",
                table: "SalesHeaders");

            migrationBuilder.DropIndex(
                name: "IX_SalesHeaders_StaffId",
                table: "SalesHeaders");

            migrationBuilder.DropColumn(
                name: "StaffId",
                table: "SalesHeaders");
        }
    }
}
