namespace BillingManagementSystem.Application.Dtos.DealerSalesReport
{
    /// <summary>
    /// Daily breakdown data for a given month.
    /// </summary>
    public class DealerDailyBreakdownDto
    {
        /// <summary>Month label, e.g. "February 2026".</summary>
        public string MonthLabel { get; set; } = string.Empty;

        /// <summary>Total sales for the month.</summary>
        public decimal MonthTotal { get; set; }

        /// <summary>Daily sales rows.</summary>
        public List<DailySalesItem> Days { get; set; } = new();
    }

    public class DailySalesItem
    {
        /// <summary>The date, e.g. "Feb 1, 2026".</summary>
        public string DateLabel { get; set; } = string.Empty;

        /// <summary>The raw date for charting.</summary>
        public DateTime Date { get; set; }

        /// <summary>Total sales for the day.</summary>
        public decimal Sales { get; set; }

        /// <summary>Percentage change compared to the previous day.</summary>
        public decimal ChangePercent { get; set; }

        /// <summary>"up" or "down".</summary>
        public string Trend { get; set; } = "up";
    }
}
