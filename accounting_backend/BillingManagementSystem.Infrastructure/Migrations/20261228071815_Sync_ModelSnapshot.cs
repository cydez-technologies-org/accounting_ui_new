using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BillingManagementSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Sync_ModelSnapshot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // No-op: resyncs ModelSnapshot.cs only. PaymentGatewayAccounts was
            // already created by Add_PaymentGatewayAccounts; this migration's
            // auto-generated Up() duplicated it because the tracked snapshot
            // file had regressed via git reset --hard.
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
