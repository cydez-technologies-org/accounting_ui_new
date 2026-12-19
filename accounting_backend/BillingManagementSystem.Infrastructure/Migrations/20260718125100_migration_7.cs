using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BillingManagementSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class migration_7 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "HomeModuleSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StoreId = table.Column<int>(type: "int", nullable: true),
                    RetailModule = table.Column<bool>(type: "bit", nullable: false),
                    RentalModule = table.Column<bool>(type: "bit", nullable: false),
                    LaundryModule = table.Column<bool>(type: "bit", nullable: false),
                    ServiceRegisterModule = table.Column<bool>(type: "bit", nullable: false),
                    KotModule = table.Column<bool>(type: "bit", nullable: false),
                    ResortModule = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HomeModuleSettings", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_HomeModuleSettings_StoreId",
                table: "HomeModuleSettings",
                column: "StoreId",
                unique: true,
                filter: "[StoreId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "HomeModuleSettings");
        }
    }
}
