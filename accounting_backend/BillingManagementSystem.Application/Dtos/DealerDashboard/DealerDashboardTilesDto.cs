namespace BillingManagementSystem.Application.Dtos.DealerDashboard
{
    /// <summary>
    /// Tile/stats data for the dealer dashboard.
    /// </summary>
    public class DealerDashboardTilesDto
    {
        public int TotalCustomers { get; set; }
        public int ActiveCustomers { get; set; }
        public int TrialCustomers { get; set; }
        public int ExpiringSoon { get; set; }
        public decimal SalesMtd { get; set; }

        /// <summary>New customers added this month.</summary>
        public int NewThisMonth { get; set; }

        /// <summary>Percentage change in Sales MTD vs last month.</summary>
        public decimal SalesMtdChangePercent { get; set; }
    }
}
