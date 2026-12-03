using BillingManagementSystem.Application.Dtos.DealerSalesReport;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IDealerSalesReportService
    {
        /// <summary>
        /// Get KPI summary tiles (today, this month, last month, FY, avg daily).
        /// </summary>
        Task<DealerSalesKpiDto> GetKpiAsync(int dealerId);

        /// <summary>
        /// Get monthly revenue chart data and month-on-month comparison.
        /// </summary>
        Task<DealerSalesRevenueDto> GetRevenueAsync(int dealerId);

        /// <summary>
        /// Get daily sales breakdown for a given month (defaults to current month).
        /// </summary>
        Task<DealerDailyBreakdownDto> GetDailyBreakdownAsync(int dealerId, int? year = null, int? month = null);

        /// <summary>
        /// Get customer-wise sales breakdown across the last 6 months, optionally filtered by executive.
        /// </summary>
        Task<DealerCustomerSalesDto> GetCustomerSalesAsync(int dealerId, int? executiveId = null);

        /// <summary>
        /// Get executive-wise sales breakdown across the last 6 months.
        /// </summary>
        Task<DealerExecutiveSalesDto> GetExecutiveSalesAsync(int dealerId);
    }
}
