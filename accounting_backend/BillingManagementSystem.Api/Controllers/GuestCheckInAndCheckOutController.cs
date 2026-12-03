using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "SuperAdmin,Administrator,Manager,Staff")]
    public class GuestCheckInAndCheckOutController : ControllerBase
    {
        private readonly IGuestCheckInService _service;

        public GuestCheckInAndCheckOutController(IGuestCheckInService service)
        {
            _service = service;
        }

        [HttpGet("history/{branchId}")]
        public async Task<IActionResult> GetHistory(int branchId, [FromQuery] DateTime? fromDate = null, [FromQuery] DateTime? toDate = null, [FromQuery] string? status = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        {
            CheckInStatus? statusEnum = null;
            bool? advanceBooked = null;

            if (!string.IsNullOrEmpty(status))
            {
                if (status.Equals("AdvanceBooked", StringComparison.OrdinalIgnoreCase) ||
                    status.Equals("Advance Booked", StringComparison.OrdinalIgnoreCase))
                {
                    statusEnum = CheckInStatus.CheckedIn;
                    advanceBooked = true;
                }
                else if (!Enum.TryParse<CheckInStatus>(status, true, out var parsed))
                {
                    return BadRequest(new { Message = "Invalid status. Valid values: CheckedIn, CheckedOut, Cancelled, AdvanceBooked" });
                }
                else
                {
                    statusEnum = parsed;
                    if (parsed == CheckInStatus.CheckedIn)
                        advanceBooked = false;
                }
            }

            var result = await _service.GetCheckInHistoryAsync(branchId, fromDate, toDate, statusEnum, advanceBooked, page, pageSize);
            return Ok(result);
        }
    }
}
