using BillingManagementSystem.Application.Dtos.StatementOfAccount;
using BillingManagementSystem.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class StatementOfAccountController(IStatementOfAccountService service) : ControllerBase
    {
        // GET: api/StatementOfAccount?customerId=1&fromDate=2026-07-01&toDate=2026-07-18&branchId=2
        // GET: api/StatementOfAccount?vendorId=1&fromDate=2026-07-01&toDate=2026-07-18&branchId=2
        [HttpGet]
        public async Task<ActionResult<StatementOfAccountResponse>> Get([FromQuery] int? customerId, [FromQuery] int? vendorId, [FromQuery] DateTime? fromDate, [FromQuery] DateTime? toDate, [FromQuery] int? branchId)
        {
            if ((!customerId.HasValue || customerId <= 0) && (!vendorId.HasValue || vendorId <= 0))
            {
                return BadRequest(new { success = false, message = "customerId or vendorId is required." });
            }

            try
            {
                var statement = await service.GetStatementAsync(customerId, vendorId, fromDate, toDate, branchId);
                return Ok(statement);
            }
            catch (ArgumentException ex)
            {
                return NotFound(new { success = false, message = ex.Message });
            }
        }
    }
}
