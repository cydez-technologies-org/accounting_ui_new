using System;
using System.Collections.Generic;

namespace BillingManagementSystem.Application.Dtos.Reports
{
    /// <summary>
    /// Day-wise analysis report response
    /// </summary>
    public class DayWiseAnalysisDto
    {
        /// <summary>
        /// The date for which the analysis is generated
        /// </summary>
        public DateTime Date { get; set; }

        /// <summary>
        /// Total Sales section
        /// </summary>
        public SalesAnalysisDto TotalSales { get; set; } = new();

        /// <summary>
        /// Profit Margin section
        /// </summary>
        public ProfitMarginAnalysisDto ProfitMargin { get; set; } = new();

        /// <summary>
        /// Monthly performance for last 3 months
        /// </summary>
        public List<MonthlyPerformanceDto> MonthlyPerformance { get; set; } = new();
    }

    /// <summary>
    /// Total Sales analysis with quarter comparison
    /// </summary>
    public class SalesAnalysisDto
    {
        /// <summary>
        /// Total sales amount for the selected date/period
        /// </summary>
        public decimal Amount { get; set; }

        /// <summary>
        /// Percentage change vs last quarter (e.g., +9 or -4)
        /// </summary>
        public decimal PercentageVsLastQuarter { get; set; }

        /// <summary>
        /// Comparison text (e.g., "+9% vs last quarter")
        /// </summary>
        public string ComparisonText { get; set; } = string.Empty;

        /// <summary>
        /// Graph data points for sales trend (last 7 days)
        /// </summary>
        public List<GraphPointDto> GraphData { get; set; } = new();
    }

    /// <summary>
    /// Profit Margin analysis with quarter comparison
    /// </summary>
    public class ProfitMarginAnalysisDto
    {
        /// <summary>
        /// Profit margin amount (Sales - Purchase Cost)
        /// </summary>
        public decimal Amount { get; set; }

        /// <summary>
        /// Percentage change vs last quarter (e.g., +9 or -4)
        /// </summary>
        public decimal PercentageVsLastQuarter { get; set; }

        /// <summary>
        /// Comparison text (e.g., "-4% vs last quarter")
        /// </summary>
        public string ComparisonText { get; set; } = string.Empty;

        /// <summary>
        /// Graph data points for profit trend (last 7 days)
        /// </summary>
        public List<GraphPointDto> GraphData { get; set; } = new();
    }

    /// <summary>
    /// Graph data point for trend charts
    /// </summary>
    public class GraphPointDto
    {
        /// <summary>
        /// Date of the data point
        /// </summary>
        public DateTime Date { get; set; }

        /// <summary>
        /// Day name (e.g., "Mon", "Tue")
        /// </summary>
        public string DayName { get; set; } = string.Empty;

        /// <summary>
        /// Value/Amount for this data point
        /// </summary>
        public decimal Value { get; set; }
    }

    /// <summary>
    /// Monthly performance data
    /// </summary>
    public class MonthlyPerformanceDto
    {
        /// <summary>
        /// Month name (e.g., "January")
        /// </summary>
        public string MonthName { get; set; } = string.Empty;

        /// <summary>
        /// Month number (1-12)
        /// </summary>
        public int Month { get; set; }

        /// <summary>
        /// Year
        /// </summary>
        public int Year { get; set; }

        /// <summary>
        /// Total sales amount for the month
        /// </summary>
        public decimal Amount { get; set; }
    }
}
