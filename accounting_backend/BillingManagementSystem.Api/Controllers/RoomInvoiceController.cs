using BillingManagementSystem.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "SuperAdmin,Administrator,Manager,Staff")]
    public class RoomInvoiceController : ControllerBase
    {
        private readonly IGuestCheckInService _service;

        public RoomInvoiceController(IGuestCheckInService service)
        {
            _service = service;
        }

        [HttpGet("{branchId}")]
        public async Task<IActionResult> GetAll(int branchId, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, [FromQuery] string? search = null)
        {
            var result = await _service.GetRoomInvoicesAsync(branchId, page, pageSize, search);
            return Ok(result);
        }

        [HttpGet("by-invoiceno/{invoiceNo}")]
        public async Task<IActionResult> GetByInvoiceNo(string invoiceNo)
        {
            var result = await _service.GetByInvoiceNoAsync(invoiceNo);
            if (result == null) return NotFound(new { Message = "Invoice not found" });
            return Ok(result);
        }
    }
}
