using BillingManagementSystem.Application.Dtos.ExpenseTracker;
using BillingManagementSystem.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    /// <summary>
    /// Simple income / expense tracker with a date-range report and running balance.
    /// </summary>
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class ExpenseTrackerController(IExpenseTrackerService service) : ControllerBase
    {
        /// <summary>
        /// Entries between fromDate and toDate (both inclusive), oldest first, each with the running balance.
        /// Defaults to the current month when the dates are omitted.
        /// </summary>
        [HttpGet]
        public async Task<ActionResult<ExpenseTrackerReportDto>> GetReport(
            [FromQuery] DateTime? fromDate = null,
            [FromQuery] DateTime? toDate = null)
        {
            try
            {
                return Ok(await service.GetReportAsync(fromDate, toDate));
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpGet("{id:int}")]
        public async Task<ActionResult<ExpenseTrackerEntryDto>> GetById(int id)
        {
            var entry = await service.GetByIdAsync(id);
            if (entry == null) return NotFound();
            return Ok(entry);
        }

        [HttpPost]
        public async Task<ActionResult<ExpenseTrackerEntryDto>> Create(SaveExpenseTrackerEntryDto dto)
        {
            try
            {
                var created = await service.CreateAsync(dto);
                return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpPut("{id:int}")]
        public async Task<ActionResult<ExpenseTrackerEntryDto>> Update(int id, SaveExpenseTrackerEntryDto dto)
        {
            try
            {
                var updated = await service.UpdateAsync(id, dto);
                if (updated == null) return NotFound();
                return Ok(updated);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        /// <summary>
        /// Switch an entry between Planned and Actual. Only Actual entries affect totals and balance.
        /// </summary>
        [HttpPatch("{id:int}/status")]
        public async Task<ActionResult<ExpenseTrackerEntryDto>> UpdateStatus(int id, UpdateExpenseTrackerStatusDto dto)
        {
            try
            {
                var updated = await service.UpdateStatusAsync(id, dto.Status);
                if (updated == null) return NotFound();
                return Ok(updated);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpDelete("{id:int}")]
        public async Task<ActionResult> Delete(int id)
        {
            var deleted = await service.DeleteAsync(id);
            if (!deleted) return NotFound();
            return NoContent();
        }
    }
}
