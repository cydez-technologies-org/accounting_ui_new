using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BillingManagementSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class migration_edbin_16 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "ExpectedAmount",
                table: "CrmProposals",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpectedClosingDate",
                table: "CrmProposals",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ParentProposalId",
                table: "CrmProposals",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Priority",
                table: "CrmProposals",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProposalNumber",
                table: "CrmProposals",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProposalTitle",
                table: "CrmProposals",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RevisionNumber",
                table: "CrmProposals",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "CategoryId",
                table: "CrmProducts",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CrmProductCategories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StoreId = table.Column<int>(type: "int", nullable: false),
                    CategoryName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Order = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CrmProductCategories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CrmProductCategories_Stores_StoreId",
                        column: x => x.StoreId,
                        principalTable: "Stores",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CrmProposals_ParentProposalId",
                table: "CrmProposals",
                column: "ParentProposalId");

            migrationBuilder.CreateIndex(
                name: "IX_CrmProducts_CategoryId",
                table: "CrmProducts",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_CrmProductCategories_StoreId",
                table: "CrmProductCategories",
                column: "StoreId");

            migrationBuilder.AddForeignKey(
                name: "FK_CrmProducts_CrmProductCategories_CategoryId",
                table: "CrmProducts",
                column: "CategoryId",
                principalTable: "CrmProductCategories",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_CrmProposals_CrmProposals_ParentProposalId",
                table: "CrmProposals",
                column: "ParentProposalId",
                principalTable: "CrmProposals",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CrmProducts_CrmProductCategories_CategoryId",
                table: "CrmProducts");

            migrationBuilder.DropForeignKey(
                name: "FK_CrmProposals_CrmProposals_ParentProposalId",
                table: "CrmProposals");

            migrationBuilder.DropTable(
                name: "CrmProductCategories");

            migrationBuilder.DropIndex(
                name: "IX_CrmProposals_ParentProposalId",
                table: "CrmProposals");

            migrationBuilder.DropIndex(
                name: "IX_CrmProducts_CategoryId",
                table: "CrmProducts");

            migrationBuilder.DropColumn(
                name: "ExpectedAmount",
                table: "CrmProposals");

            migrationBuilder.DropColumn(
                name: "ExpectedClosingDate",
                table: "CrmProposals");

            migrationBuilder.DropColumn(
                name: "ParentProposalId",
                table: "CrmProposals");

            migrationBuilder.DropColumn(
                name: "Priority",
                table: "CrmProposals");

            migrationBuilder.DropColumn(
                name: "ProposalNumber",
                table: "CrmProposals");

            migrationBuilder.DropColumn(
                name: "ProposalTitle",
                table: "CrmProposals");

            migrationBuilder.DropColumn(
                name: "RevisionNumber",
                table: "CrmProposals");

            migrationBuilder.DropColumn(
                name: "CategoryId",
                table: "CrmProducts");
        }
    }
}
