using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BillingManagementSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Add_PaymentGatewayAccounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "CashDiscountInGenerateBill",
                table: "GeneralSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "PaymentGatewayAccounts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StoreId = table.Column<int>(type: "int", nullable: false),
                    BranchId = table.Column<int>(type: "int", nullable: true),
                    Provider = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    KeyId = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    KeySecretEncrypted = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: false),
                    KeySecretLast4 = table.Column<string>(type: "nvarchar(4)", maxLength: 4, nullable: true),
                    WebhookToken = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    WebhookSecretEncrypted = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: false),
                    IsLiveMode = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    VerifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastWebhookAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DisconnectedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentGatewayAccounts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PaymentGatewayAccounts_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PaymentGatewayAccounts_Stores_StoreId",
                        column: x => x.StoreId,
                        principalTable: "Stores",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentGatewayAccounts_BranchId",
                table: "PaymentGatewayAccounts",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentGatewayAccounts_StoreId_BranchId",
                table: "PaymentGatewayAccounts",
                columns: new[] { "StoreId", "BranchId" },
                unique: true,
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentGatewayAccounts_WebhookToken",
                table: "PaymentGatewayAccounts",
                column: "WebhookToken");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PaymentGatewayAccounts");

            migrationBuilder.DropColumn(
                name: "CashDiscountInGenerateBill",
                table: "GeneralSettings");
        }
    }
}
