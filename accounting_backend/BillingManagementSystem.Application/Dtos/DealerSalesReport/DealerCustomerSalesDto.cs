namespace BillingManagementSystem.Application.Dtos.DealerSalesReport
{
    /// <summary>
    /// Customer-wise sales breakdown across the last N months.
    /// </summary>
    public class DealerCustomerSalesDto
    {
        /// <summary>Column headers, e.g. ["SEP '25", "OCT '25", …].</summary>
        public List<string> MonthColumns { get; set; } = new();

        /// <summary>Per-customer rows.</summary>
        public List<CustomerSalesRow> Customers { get; set; } = new();

        /// <summary>Total sales per month column (same order as MonthColumns).</summary>
        public List<decimal> MonthTotals { get; set; } = new();

        /// <summary>Grand total across all months.</summary>
        public decimal GrandTotal { get; set; }

        /// <summary>Available executives for filtering.</summary>
        public List<ExecutiveOption> Executives { get; set; } = new();
    }

    public class CustomerSalesRow
    {
        public int CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string Location { get; set; } = string.Empty;
        public string ExecutiveName { get; set; } = string.Empty;

        /// <summary>Sales amounts per month column (same order as MonthColumns). Null = no sales.</summary>
        public List<decimal?> MonthlySales { get; set; } = new();

        /// <summary>Sum of all months for this customer.</summary>
        public decimal Total { get; set; }
    }

    public class ExecutiveOption
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }
}
