using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BillingManagementSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class migration_edbin_43 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "IceProductionTimings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StoreId = table.Column<int>(type: "int", nullable: true),
                    NotSaleableFromHour = table.Column<int>(type: "int", nullable: false),
                    NotSaleableToHour = table.Column<int>(type: "int", nullable: false),
                    HalfProductionFromHour = table.Column<int>(type: "int", nullable: false),
                    HalfProductionToHour = table.Column<int>(type: "int", nullable: false),
                    FullProductionFromHour = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IceProductionTimings", x => x.Id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "IceProductionTimings");
        }
    }
}
