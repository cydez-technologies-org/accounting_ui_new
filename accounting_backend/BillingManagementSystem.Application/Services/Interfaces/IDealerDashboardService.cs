using BillingManagementSystem.Application.Dtos.DealerDashboard;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IDealerDashboardService
    {
        /// <summary>
        /// Get tile/stats data for the dealer dashboard.
        /// </summary>
        Task<DealerDashboardTilesDto> GetTilesAsync(int dealerId);

        /// <summary>
        /// Get graph data (sales trend + subscription donut) for the dealer dashboard.
        /// </summary>
        /// <param name="dealerId">The dealer's ID.</param>
        /// <param name="period">"daily" or "monthly".</param>
        /// <param name="days">Number of days to look back for daily trend (default 30).</param>
        Task<DealerDashboardGraphDto> GetGraphDataAsync(int dealerId, string period = "daily", int days = 30);

        /// <summary>
        /// Get executive performance table + top executive for the dealer dashboard.
        /// </summary>
        Task<ExecutivePerformanceDto> GetExecutivePerformanceAsync(int dealerId);

        /// <summary>
        /// Get recent activity feed for the dealer dashboard (derived from assignments).
        /// </summary>
        /// <param name="dealerId">The dealer's ID.</param>
        /// <param name="count">Max number of recent activities to return.</param>
        Task<RecentActivityDto> GetRecentActivityAsync(int dealerId, int count = 10);
    }
}
