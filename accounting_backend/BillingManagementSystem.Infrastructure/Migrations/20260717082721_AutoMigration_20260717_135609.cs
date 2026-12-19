using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BillingManagementSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AutoMigration_20260717_135609 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "DueDate",
                table: "CrmTasks",
                newName: "ActionDate");

            migrationBuilder.RenameColumn(
                name: "NextFollowUpDate",
                table: "CrmLeads",
                newName: "ActionDate");

            migrationBuilder.DropColumn(
                name: "CreditDuedate",
                table: "Customers");

            migrationBuilder.AddColumn<int>(
                name: "CreditDuedate",
                table: "Customers",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<TimeSpan>(
                name: "ActionTime",
                table: "CrmTasks",
                type: "time",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Action",
                table: "CrmLeads",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ActionTime",
                table: "CrmTasks");

            migrationBuilder.DropColumn(
                name: "Action",
                table: "CrmLeads");

            migrationBuilder.RenameColumn(
                name: "ActionDate",
                table: "CrmTasks",
                newName: "DueDate");

            migrationBuilder.RenameColumn(
                name: "ActionDate",
                table: "CrmLeads",
                newName: "NextFollowUpDate");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreditDuedate",
                table: "Customers",
                type: "datetime2",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);
        }
    }
}
