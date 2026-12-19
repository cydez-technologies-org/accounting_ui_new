using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BillingManagementSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class migration_2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LeadStatusId",
                table: "CrmLeads",
                type: "int",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "PriorityName",
                table: "CrmLeadPriorities",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<int>(
                name: "Order",
                table: "CrmLeadPriorities",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "CrmLeadStatuses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StoreId = table.Column<int>(type: "int", nullable: false),
                    StatusName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Order = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CrmLeadStatuses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CrmLeadStatuses_Stores_StoreId",
                        column: x => x.StoreId,
                        principalTable: "Stores",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CrmLeads_LeadStatusId",
                table: "CrmLeads",
                column: "LeadStatusId");

            migrationBuilder.CreateIndex(
                name: "IX_CrmLeadStatuses_StoreId",
                table: "CrmLeadStatuses",
                column: "StoreId");

            migrationBuilder.AddForeignKey(
                name: "FK_CrmLeads_CrmLeadStatuses_LeadStatusId",
                table: "CrmLeads",
                column: "LeadStatusId",
                principalTable: "CrmLeadStatuses",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CrmLeads_CrmLeadStatuses_LeadStatusId",
                table: "CrmLeads");

            migrationBuilder.DropTable(
                name: "CrmLeadStatuses");

            migrationBuilder.DropIndex(
                name: "IX_CrmLeads_LeadStatusId",
                table: "CrmLeads");

            migrationBuilder.DropColumn(
                name: "LeadStatusId",
                table: "CrmLeads");

            migrationBuilder.DropColumn(
                name: "Order",
                table: "CrmLeadPriorities");

            migrationBuilder.AlterColumn<int>(
                name: "PriorityName",
                table: "CrmLeadPriorities",
                type: "int",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);
        }
    }
}
