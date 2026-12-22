using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BillingManagementSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class addCrmModule2July18 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ReferredByUserId",
                table: "CrmLeads",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_CrmLeads_ReferredByUserId",
                table: "CrmLeads",
                column: "ReferredByUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_CrmLeads_AspNetUsers_ReferredByUserId",
                table: "CrmLeads",
                column: "ReferredByUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CrmLeads_AspNetUsers_ReferredByUserId",
                table: "CrmLeads");

            migrationBuilder.DropIndex(
                name: "IX_CrmLeads_ReferredByUserId",
                table: "CrmLeads");

            migrationBuilder.DropColumn(
                name: "ReferredByUserId",
                table: "CrmLeads");
        }
    }
}
