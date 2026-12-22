using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BillingManagementSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class migration_abin_3 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CrmProductId",
                table: "CrmLeads",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LinkedItemId",
                table: "CrmLeads",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CrmProducts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StoreId = table.Column<int>(type: "int", nullable: false),
                    ProductName = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CrmProducts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CrmProducts_Stores_StoreId",
                        column: x => x.StoreId,
                        principalTable: "Stores",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CrmLeads_CrmProductId",
                table: "CrmLeads",
                column: "CrmProductId");

            migrationBuilder.CreateIndex(
                name: "IX_CrmLeads_LinkedItemId",
                table: "CrmLeads",
                column: "LinkedItemId");

            migrationBuilder.CreateIndex(
                name: "IX_CrmProducts_StoreId",
                table: "CrmProducts",
                column: "StoreId");

            migrationBuilder.AddForeignKey(
                name: "FK_CrmLeads_CrmProducts_CrmProductId",
                table: "CrmLeads",
                column: "CrmProductId",
                principalTable: "CrmProducts",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_CrmLeads_Items_LinkedItemId",
                table: "CrmLeads",
                column: "LinkedItemId",
                principalTable: "Items",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CrmLeads_CrmProducts_CrmProductId",
                table: "CrmLeads");

            migrationBuilder.DropForeignKey(
                name: "FK_CrmLeads_Items_LinkedItemId",
                table: "CrmLeads");

            migrationBuilder.DropTable(
                name: "CrmProducts");

            migrationBuilder.DropIndex(
                name: "IX_CrmLeads_CrmProductId",
                table: "CrmLeads");

            migrationBuilder.DropIndex(
                name: "IX_CrmLeads_LinkedItemId",
                table: "CrmLeads");

            migrationBuilder.DropColumn(
                name: "CrmProductId",
                table: "CrmLeads");

            migrationBuilder.DropColumn(
                name: "LinkedItemId",
                table: "CrmLeads");
        }
    }
}
