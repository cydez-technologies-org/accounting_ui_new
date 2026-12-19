using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BillingManagementSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class migration_abin_13 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CrmLeads_CrmLeadStatuses_LeadStatusId",
                table: "CrmLeads");

            migrationBuilder.DropIndex(
                name: "IX_CrmLeads_LeadStatusId",
                table: "CrmLeads");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_CrmLeads_LeadStatusId",
                table: "CrmLeads",
                column: "LeadStatusId");

            migrationBuilder.AddForeignKey(
                name: "FK_CrmLeads_CrmLeadStatuses_LeadStatusId",
                table: "CrmLeads",
                column: "LeadStatusId",
                principalTable: "CrmLeadStatuses",
                principalColumn: "Id");
        }
    }
}
