namespace BillingManagementSystem.Application.Dtos.DealerSalesReport
{
    /// <summary>
    /// Executive-wise sales breakdown across the last N months.
    /// </summary>
    public class DealerExecutiveSalesDto
    {
        /// <summary>Column headers, e.g. ["SEP '25", "OCT '25", …].</summary>
        public List<string> MonthColumns { get; set; } = new();

        /// <summary>Per-executive rows.</summary>
        public List<ExecutiveSalesRow> Executives { get; set; } = new();

        /// <summary>Total sales per month column (same order as MonthColumns).</summary>
        public List<decimal> MonthTotals { get; set; } = new();

        /// <summary>Grand total across all months.</summary>
        public decimal GrandTotal { get; set; }
    }

    public class ExecutiveSalesRow
    {
        public int ExecutiveId { get; set; }
        public string ExecutiveName { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;

        /// <summary>Number of customers under this executive's stores.</summary>
        public int CustomerCount { get; set; }

        /// <summary>Sales amounts per month column (same order as MonthColumns). Null = no sales.</summary>
        public List<decimal?> MonthlySales { get; set; } = new();

        /// <summary>Sum of all months for this executive.</summary>
        public decimal Total { get; set; }
    }
}
