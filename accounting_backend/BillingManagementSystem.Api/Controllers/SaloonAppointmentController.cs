using BillingManagementSystem.Application.Dtos.SaloonAppointment;
using BillingManagementSystem.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class SaloonAppointmentController(ISaloonAppointmentService service) : ControllerBase
    {
        [HttpPost("add")]
        public async Task<IActionResult> Add([FromBody] CreateSaloonAppointmentDto dto)
        {
            var result = await service.CreateAsync(dto);
            if (!result.Success)
                return result.Conflict
                    ? Conflict(new { success = false, message = result.Message })
                    : BadRequest(new { success = false, message = result.Message });
            return Ok(result);
        }

        [HttpPut("update/{id}")]
        public async Task<IActionResult> Update(int id, [FromBody] UpdateSaloonAppointmentDto dto)
        {
            var result = await service.UpdateAsync(id, dto);
            if (!result.Success)
                return result.Conflict
                    ? Conflict(new { success = false, message = result.Message })
                    : BadRequest(new { success = false, message = result.Message });
            return Ok(result);
        }

        [HttpPut("complete/{id}")]
        public async Task<IActionResult> Complete(int id, [FromBody] CompleteSaloonAppointmentDto dto)
        {
            var result = await service.CompleteAsync(id, dto);
            if (!result.Success) return BadRequest(new { message = result.Message });
            return Ok(result);
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            var result = await service.DeleteAsync(id);
            if (!result.Success) return BadRequest(new { message = result.Message });
            return Ok(result);
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            var appointment = await service.GetByIdAsync(id);
            if (appointment == null) return NotFound();
            return Ok(appointment);
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var appointments = await service.GetAllAsync();
            return Ok(appointments);
        }

        // Calendar: appointments on a specific day. date format e.g. 2026-09-12 or 12-09-2026
        [HttpGet("by-date")]
        public async Task<IActionResult> GetByDate([FromQuery] DateTime date)
        {
            var appointments = await service.GetByDateAsync(date);
            return Ok(appointments);
        }

        // Calendar: all appointments in a month. Defaults to current year/month.
        [HttpGet("by-month")]
        public async Task<IActionResult> GetByMonth([FromQuery] int? year, [FromQuery] int? month)
        {
            var now = DateTime.UtcNow;
            var appointments = await service.GetByMonthAsync(year ?? now.Year, month ?? now.Month);
            return Ok(appointments);
        }
    }
}
