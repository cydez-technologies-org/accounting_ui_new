namespace BillingManagementSystem.Application.Dtos.DealerSalesReport
{
    /// <summary>
    /// Monthly revenue data for charts and month-on-month comparison.
    /// </summary>
    public class DealerSalesRevenueDto
    {
        /// <summary>Monthly revenue bars for the bar chart (full FY).</summary>
        public List<MonthlyRevenuePoint> MonthlyRevenue { get; set; } = new();

        /// <summary>Month-on-month comparison list (last N months).</summary>
        public List<MonthOnMonthItem> MonthOnMonth { get; set; } = new();
    }

    public class MonthlyRevenuePoint
    {
        /// <summary>Short label, e.g. "Apr '25".</summary>
        public string Label { get; set; } = string.Empty;

        /// <summary>Total revenue for the month.</summary>
        public decimal Revenue { get; set; }

        /// <summary>Number of invoices in the month.</summary>
        public int InvoiceCount { get; set; }
    }

    public class MonthOnMonthItem
    {
        /// <summary>Full month label, e.g. "Jan 2026".</summary>
        public string Month { get; set; } = string.Empty;

        /// <summary>Total amount for the month.</summary>
        public decimal Amount { get; set; }

        /// <summary>Percentage change compared to the previous month.</summary>
        public decimal ChangePercent { get; set; }

        /// <summary>"up" or "down".</summary>
        public string Trend { get; set; } = "up";
    }
}
