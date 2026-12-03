using BillingManagementSystem.Application.Dtos.Printer;
using BillingManagementSystem.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/kot/printer")]
    public class PrinterController(IPrinterService service) : ControllerBase
    {
        /// <summary>
        /// Save a new printer configuration with assigned categories
        /// </summary>
        [HttpPost("save")]
        public async Task<IActionResult> Save(CreatePrinterDto dto)
        {
            try
            {
                var result = await service.SaveAsync(dto);
                return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
            }
            catch (Exception ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        /// <summary>
        /// Get all printers for a branch with their assigned categories
        /// </summary>
        [HttpGet("list")]
        public async Task<IActionResult> GetByBranch([FromQuery] int branchId)
        {
            var result = await service.GetByBranchAsync(branchId);
            return Ok(result);
        }

        /// <summary>
        /// Get a specific printer by ID with assigned categories
        /// </summary>
        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            var result = await service.GetByIdAsync(id);
            if (result == null)
                return NotFound(new { Message = "Printer not found." });
            return Ok(result);
        }

        /// <summary>
        /// Update printer configuration and category assignments
        /// </summary>
        [HttpPut("{id}")]
        public async Task<IActionResult> Update(int id, UpdatePrinterDto dto)
        {
            try
            {
                var updated = await service.UpdateAsync(id, dto);
                if (!updated)
                    return NotFound(new { Message = "Printer not found." });
                return Ok(new { Message = "Printer updated successfully." });
            }
            catch (Exception ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        /// <summary>
        /// Delete a printer and its category assignments
        /// </summary>
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            var deleted = await service.DeleteAsync(id);
            if (!deleted)
                return NotFound(new { Message = "Printer not found." });
            return Ok(new { Message = "Printer deleted successfully." });
        }
    }
}
