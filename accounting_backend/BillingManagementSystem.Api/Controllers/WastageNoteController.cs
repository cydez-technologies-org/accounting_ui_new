using BillingManagementSystem.Application.Dtos.DeliveryItemNote;
using BillingManagementSystem.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Threading.Tasks;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class DeliveryItemNoteController : ControllerBase
    {
        private readonly IDeliveryItemNoteService _service;

        public DeliveryItemNoteController(IDeliveryItemNoteService service)
        {
            _service = service;
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateDeliveryItemNoteDto dto)
        {
            var result = await _service.CreateAsync(dto);
            return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var result = await _service.GetAllAsync();
            return Ok(result);
        }

        [HttpGet("generate-din-number")]
        public async Task<IActionResult> GenerateDINNumber()
        {
            var dinNumber = await _service.GenerateDINNumberAsync();
            return Ok(new { dinNumber });
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            var result = await _service.GetByIdAsync(id);
            if (result == null) return NotFound();
            return Ok(result);
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> Update(int id, [FromBody] CreateDeliveryItemNoteDto dto)
        {
            try
            {
                var result = await _service.UpdateAsync(id, dto);
                return Ok(new { message = "Updated successfully", data = result });
            }
            catch (Exception ex)
            {
                return NotFound(new { message = ex.Message });
            }
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            var result = await _service.DeleteAsync(id);
            if (!result) return NotFound(new { message = "Delivery item note not found" });
            return Ok(new { message = "Deleted successfully" });
        }

        /// <summary>
        /// Report with optional date range filter.
        /// GET /api/DeliveryItemNote/report?startDate=2026-06-01&endDate=2026-06-30
        /// </summary>
        [HttpGet("report")]
        public async Task<IActionResult> GetReport([FromQuery] DateTime? startDate, [FromQuery] DateTime? endDate, [FromQuery] int? ledgerId)
        {
            var result = await _service.GetReportAsync(startDate, endDate, ledgerId);
            return Ok(result);
        }

        /// <summary>
        /// Stock movement history for a specific item across all DeliveryItemNotes.
        /// GET /api/DeliveryItemNote/stock-movement?itemId=12
        /// </summary>
        [HttpGet("stock-movement")]
        public async Task<IActionResult> GetStockMovement([FromQuery] int itemId)
        {
            var result = await _service.GetStockMovementAsync(itemId);
            return Ok(result);
        }
    }
}
