using BillingManagementSystem.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "Dealer,Executive")]
    public class DealerSalesReportController : ControllerBase
    {
        private const string DealerContextMissing = "Dealer context missing from token.";
        private readonly IDealerSalesReportService _service;

        public DealerSalesReportController(IDealerSalesReportService service)
        {
            _service = service;
        }

        /// <summary>
        /// GET api/dealersalesreport/kpi
        /// Returns KPI summary tiles (today, this month, last month, FY, avg daily).
        /// </summary>
        [HttpGet("kpi")]
        public async Task<IActionResult> GetKpi()
        {
            var dealerId = GetDealerIdFromClaims();
            if (!dealerId.HasValue)
                return Forbid(DealerContextMissing);

            var result = await _service.GetKpiAsync(dealerId.Value);
            return Ok(result);
        }

        /// <summary>
        /// GET api/dealersalesreport/revenue
        /// Returns monthly revenue chart data and month-on-month comparison.
        /// </summary>
        [HttpGet("revenue")]
        public async Task<IActionResult> GetRevenue()
        {
            var dealerId = GetDealerIdFromClaims();
            if (!dealerId.HasValue)
                return Forbid(DealerContextMissing);

            var result = await _service.GetRevenueAsync(dealerId.Value);
            return Ok(result);
        }

        /// <summary>
        /// GET api/dealersalesreport/daily-breakdown?year=2026&amp;month=2
        /// Returns daily sales breakdown for a given month.
        /// </summary>
        [HttpGet("daily-breakdown")]
        public async Task<IActionResult> GetDailyBreakdown([FromQuery] int? year, [FromQuery] int? month)
        {
            var dealerId = GetDealerIdFromClaims();
            if (!dealerId.HasValue)
                return Forbid(DealerContextMissing);

            var result = await _service.GetDailyBreakdownAsync(dealerId.Value, year, month);
            return Ok(result);
        }

        /// <summary>
        /// GET api/dealersalesreport/customer-sales?executiveId=5
        /// Returns customer-wise sales grid for the last 6 months.
        /// </summary>
        [HttpGet("customer-sales")]
        public async Task<IActionResult> GetCustomerSales([FromQuery] int? executiveId)
        {
            var dealerId = GetDealerIdFromClaims();
            if (!dealerId.HasValue)
                return Forbid(DealerContextMissing);

            var result = await _service.GetCustomerSalesAsync(dealerId.Value, executiveId);
            return Ok(result);
        }

        /// <summary>
        /// GET api/dealersalesreport/executive-sales
        /// Returns executive-wise sales grid for the last 6 months.
        /// </summary>
        [HttpGet("executive-sales")]
        public async Task<IActionResult> GetExecutiveSales()
        {
            var dealerId = GetDealerIdFromClaims();
            if (!dealerId.HasValue)
                return Forbid(DealerContextMissing);

            var result = await _service.GetExecutiveSalesAsync(dealerId.Value);
            return Ok(result);
        }

        private int? GetDealerIdFromClaims()
        {
            var value = User.FindFirst("DealerId")?.Value;
            return int.TryParse(value, out var dealerId) ? dealerId : null;
        }
    }
}
