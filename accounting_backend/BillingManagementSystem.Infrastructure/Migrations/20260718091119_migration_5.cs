using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BillingManagementSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class migration_5 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ClosedAt",
                table: "CrmLeads",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ClosedReason",
                table: "CrmLeads",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ConvertedAt",
                table: "CrmLeads",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ConvertedCustomerId",
                table: "CrmLeads",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsClosed",
                table: "CrmLeads",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsConverted",
                table: "CrmLeads",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ClosedAt",
                table: "CrmLeads");

            migrationBuilder.DropColumn(
                name: "ClosedReason",
                table: "CrmLeads");

            migrationBuilder.DropColumn(
                name: "ConvertedAt",
                table: "CrmLeads");

            migrationBuilder.DropColumn(
                name: "ConvertedCustomerId",
                table: "CrmLeads");

            migrationBuilder.DropColumn(
                name: "IsClosed",
                table: "CrmLeads");

            migrationBuilder.DropColumn(
                name: "IsConverted",
                table: "CrmLeads");
        }
    }
}
