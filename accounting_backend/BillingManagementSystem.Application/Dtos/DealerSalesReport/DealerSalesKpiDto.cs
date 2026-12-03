namespace BillingManagementSystem.Application.Dtos.DealerSalesReport
{
    /// <summary>
    /// KPI summary tiles for the dealer sales report page.
    /// </summary>
    public class DealerSalesKpiDto
    {
        /// <summary>Dealer company name.</summary>
        public string DealerCompanyName { get; set; } = string.Empty;

        /// <summary>Today's total sales amount.</summary>
        public decimal TodaySales { get; set; }

        /// <summary>Percentage change vs yesterday.</summary>
        public decimal TodayChangePercent { get; set; }

        /// <summary>Current month's total sales.</summary>
        public decimal ThisMonthSales { get; set; }

        /// <summary>Current month label, e.g. "Feb".</summary>
        public string ThisMonthLabel { get; set; } = string.Empty;

        /// <summary>Percentage change vs last month.</summary>
        public decimal ThisMonthChangePercent { get; set; }

        /// <summary>Last month's total sales.</summary>
        public decimal LastMonthSales { get; set; }

        /// <summary>Last month label, e.g. "Jan".</summary>
        public string LastMonthLabel { get; set; } = string.Empty;

        /// <summary>Financial year total sales (Apr to Mar).</summary>
        public decimal ThisYearSales { get; set; }

        /// <summary>Financial year label, e.g. "FY 25-26".</summary>
        public string ThisYearLabel { get; set; } = string.Empty;

        /// <summary>Percentage change vs previous FY.</summary>
        public decimal ThisYearChangePercent { get; set; }

        /// <summary>Average daily sales for the current month.</summary>
        public decimal AvgDailySales { get; set; }
    }
}
