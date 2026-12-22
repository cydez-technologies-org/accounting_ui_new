using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BillingManagementSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class migration_abin_38 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "QuickActionSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StoreId = table.Column<int>(type: "int", nullable: true),
                    PurchaseEntry = table.Column<bool>(type: "bit", nullable: false),
                    QuickAdd = table.Column<bool>(type: "bit", nullable: false),
                    PaymentVoucher = table.Column<bool>(type: "bit", nullable: false),
                    ReceiptVoucher = table.Column<bool>(type: "bit", nullable: false),
                    CrmDashboard = table.Column<bool>(type: "bit", nullable: false),
                    Leads = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuickActionSettings", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_QuickActionSettings_StoreId",
                table: "QuickActionSettings",
                column: "StoreId",
                unique: true,
                filter: "[StoreId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "QuickActionSettings");
        }
    }
}
