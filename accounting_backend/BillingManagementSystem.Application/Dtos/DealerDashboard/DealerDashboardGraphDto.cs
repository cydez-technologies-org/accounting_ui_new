namespace BillingManagementSystem.Application.Dtos.DealerDashboard
{
    /// <summary>
    /// Graph/chart data for the dealer dashboard.
    /// </summary>
    public class DealerDashboardGraphDto
    {
        /// <summary>Sales trend data points (daily or monthly).</summary>
        public List<SalesTrendPoint> SalesTrend { get; set; } = new();

        /// <summary>Subscription status breakdown for donut chart.</summary>
        public SubscriptionStatusBreakdown SubscriptionStatus { get; set; } = new();
    }

    public class SalesTrendPoint
    {
        public string Date { get; set; } = string.Empty;
        public decimal Sales { get; set; }
    }

    public class SubscriptionStatusBreakdown
    {
        public int Active { get; set; }
        public int Trial { get; set; }
        public int Expired { get; set; }
        public int Suspended { get; set; }
        public int Pending { get; set; }
    }
}
