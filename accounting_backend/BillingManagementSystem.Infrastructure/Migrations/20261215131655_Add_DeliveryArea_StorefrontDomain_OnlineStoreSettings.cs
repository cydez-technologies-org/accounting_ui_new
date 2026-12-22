using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BillingManagementSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Add_DeliveryArea_StorefrontDomain_OnlineStoreSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AllowStorePickup",
                table: "OnlineStoreSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "PickupReadyMinutes",
                table: "OnlineStoreSettings",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CoverageType",
                table: "DeliveryAreas",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Radius");

            migrationBuilder.AddColumn<string>(
                name: "DeliveryMethod",
                table: "DeliveryAreas",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "LocalDelivery");

            migrationBuilder.AddColumn<int>(
                name: "DeliveryTimeMax",
                table: "DeliveryAreas",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DeliveryTimeMin",
                table: "DeliveryAreas",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeliveryTimeUnit",
                table: "DeliveryAreas",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "Minutes");

            migrationBuilder.AddColumn<string>(
                name: "States",
                table: "DeliveryAreas",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "StorefrontDomains",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Host = table.Column<string>(type: "nvarchar(253)", maxLength: 253, nullable: false),
                    StoreId = table.Column<int>(type: "int", nullable: false),
                    BranchId = table.Column<int>(type: "int", nullable: true),
                    DomainType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    IsVerified = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StorefrontDomains", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StorefrontDomains_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_StorefrontDomains_Stores_StoreId",
                        column: x => x.StoreId,
                        principalTable: "Stores",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StorefrontDomains_BranchId",
                table: "StorefrontDomains",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_StorefrontDomains_Host",
                table: "StorefrontDomains",
                column: "Host",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StorefrontDomains_StoreId_BranchId_DomainType",
                table: "StorefrontDomains",
                columns: new[] { "StoreId", "BranchId", "DomainType" },
                unique: true,
                filter: "[DomainType] = 'Subdomain'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StorefrontDomains");

            migrationBuilder.DropColumn(
                name: "AllowStorePickup",
                table: "OnlineStoreSettings");

            migrationBuilder.DropColumn(
                name: "PickupReadyMinutes",
                table: "OnlineStoreSettings");

            migrationBuilder.DropColumn(
                name: "CoverageType",
                table: "DeliveryAreas");

            migrationBuilder.DropColumn(
                name: "DeliveryMethod",
                table: "DeliveryAreas");

            migrationBuilder.DropColumn(
                name: "DeliveryTimeMax",
                table: "DeliveryAreas");

            migrationBuilder.DropColumn(
                name: "DeliveryTimeMin",
                table: "DeliveryAreas");

            migrationBuilder.DropColumn(
                name: "DeliveryTimeUnit",
                table: "DeliveryAreas");

            migrationBuilder.DropColumn(
                name: "States",
                table: "DeliveryAreas");
        }
    }
}
