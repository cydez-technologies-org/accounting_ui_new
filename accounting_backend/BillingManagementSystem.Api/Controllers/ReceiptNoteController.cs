using BillingManagementSystem.Application.Dtos.ReceiptNote;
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
    public class ReceiptNoteController : ControllerBase
    {
        private readonly IReceiptNoteService _service;
        public ReceiptNoteController(IReceiptNoteService service)
        {
            _service = service;
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateReceiptNoteDto dto)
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

        [HttpGet("generate-rn-number")]
        public async Task<IActionResult> GenerateRNNumber()
        {
            var rnNumber = await _service.GenerateRNNumberAsync();
            return Ok(new { rnNumber });
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            var result = await _service.GetByIdAsync(id);
            if (result == null) return NotFound();
            return Ok(result);
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> Update(int id, [FromBody] CreateReceiptNoteDto dto)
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
            var note = await _service.GetByIdAsync(id);
            var result = await _service.DeleteAsync(id);
            if (!result) return NotFound(new { message = "Receipt note not found" });
            return Ok(new { message = "Deleted successfully", RNNumber = note?.RNNumber ?? "" });
        }

        [HttpGet("report")]
        public async Task<IActionResult> GetReport([FromQuery] DateTime? startDate, [FromQuery] DateTime? endDate, [FromQuery] int? ledgerId)
        {
            var result = await _service.GetReportAsync(startDate, endDate, ledgerId);
            return Ok(result);
        }

        [HttpGet("stock-movement")]
        public async Task<IActionResult> GetStockMovement([FromQuery] int itemId)
        {
            var result = await _service.GetStockMovementAsync(itemId);
            return Ok(result);
        }
    }
}