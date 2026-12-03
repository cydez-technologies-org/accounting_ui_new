using BillingManagementSystem.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "Dealer,Executive,Distributor")]
    public class DealerDashboardController : ControllerBase
    {
        private const string DealerContextMissing = "Dealer context missing from token.";
        private readonly IDealerDashboardService _dashboardService;

        public DealerDashboardController(IDealerDashboardService dashboardService)
        {
            _dashboardService = dashboardService;
        }

        /// <summary>
        /// GET api/dealerdashboard/tiles
        /// Returns tile/stat data: Total Customers, Active, Trial, Expiring Soon, Sales MTD.
        /// </summary>
        [HttpGet("tiles")]
        public async Task<IActionResult> GetTiles([FromQuery] int? dealerId = null)
        {
            var resolved = ResolveDealerId(dealerId);
            if (!resolved.HasValue)
                return Forbid(DealerContextMissing);

            var result = await _dashboardService.GetTilesAsync(resolved.Value);
            return Ok(result);
        }

        /// <summary>
        /// GET api/dealerdashboard/graph?period=daily&amp;days=30
        /// Returns sales trend + subscription status donut breakdown.
        /// </summary>
        [HttpGet("graph")]
        public async Task<IActionResult> GetGraph([FromQuery] int? dealerId = null, [FromQuery] string period = "daily", [FromQuery] int days = 30)
        {
            var resolved = ResolveDealerId(dealerId);
            if (!resolved.HasValue)
                return Forbid(DealerContextMissing);

            if (days < 1) days = 30;
            if (days > 365) days = 365;

            var result = await _dashboardService.GetGraphDataAsync(resolved.Value, period, days);
            return Ok(result);
        }

        /// <summary>
        /// GET api/dealerdashboard/executives
        /// Returns executive performance table + top executive highlight.
        /// </summary>
        [HttpGet("executives")]
        public async Task<IActionResult> GetExecutivePerformance([FromQuery] int? dealerId = null)
        {
            var resolved = ResolveDealerId(dealerId);
            if (!resolved.HasValue)
                return Forbid(DealerContextMissing);

            var result = await _dashboardService.GetExecutivePerformanceAsync(resolved.Value);
            return Ok(result);
        }

        /// <summary>
        /// GET api/dealerdashboard/activity?count=10
        /// Returns recent activity feed derived from customer assignments.
        /// </summary>
        [HttpGet("activity")]
        public async Task<IActionResult> GetRecentActivity([FromQuery] int? dealerId = null, [FromQuery] int count = 10)
        {
            var resolved = ResolveDealerId(dealerId);
            if (!resolved.HasValue)
                return Forbid(DealerContextMissing);

            if (count < 1) count = 10;
            if (count > 50) count = 50;

            var result = await _dashboardService.GetRecentActivityAsync(resolved.Value, count);
            return Ok(result);
        }

        /// <summary>
        /// Resolves the dealer ID. For Distributor role, uses the query param.
        /// For Dealer/Executive, uses JWT claims (ignoring query param).
        /// </summary>
        private int? ResolveDealerId(int? queryDealerId)
        {
            if (User.IsInRole("Distributor"))
                return queryDealerId;

            return GetDealerIdFromClaims();
        }

        private int? GetDealerIdFromClaims()
        {
            var value = User.FindFirst("DealerId")?.Value;
            return int.TryParse(value, out var dealerId) ? dealerId : null;
        }
    }
}
