using BillingManagementSystem.Application.Dtos.ServiceRegisterEntry;
using BillingManagementSystem.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class ServiceRegisterEntryController(
        IServiceRegisterEntryService service,
        IPosService posService) : ControllerBase
    {
        /// <summary>
        /// Get all entries for the current store.
        /// Optional filters: templateId, search, status, fromDate, toDate, customerId.
        /// </summary>
        [HttpGet]
        public async Task<ActionResult<IEnumerable<ServiceRegisterEntrySummaryDto>>> GetAll(
            [FromQuery] int? templateId = null,
            [FromQuery] string? search = null,
            [FromQuery] string? status = null,
            [FromQuery] DateTime? fromDate = null,
            [FromQuery] DateTime? toDate = null,
            [FromQuery] int? customerId = null)
        {
            // Date-only toDate should include the whole day.
            if (toDate.HasValue && Request.Query.TryGetValue("toDate", out var toDateRaw))
            {
                var raw = toDateRaw.ToString();
                var hasExplicitTime = !string.IsNullOrWhiteSpace(raw)
                    && (raw.Contains('T') || raw.Contains(' '));

                if (!hasExplicitTime)
                    toDate = toDate.Value.Date.AddDays(1).AddTicks(-1);
            }

            try
            {
                var entries = await service.GetAllAsync(templateId, search, status, fromDate, toDate, customerId);
                return Ok(entries);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        /// <summary>
        /// Get a single entry with all field values and items by ID.
        /// </summary>
        [HttpGet("{id:int}")]
        public async Task<ActionResult<ServiceRegisterEntryDto>> GetById(int id)
        {
            var entry = await service.GetByIdAsync(id);
            if (entry == null)
                return NotFound(new { success = false, message = "Entry not found" });

            return Ok(entry);
        }

        /// <summary>
        /// Save a new service register entry with field values and items.
        /// </summary>
        [HttpPost]
        public async Task<ActionResult> Create([FromBody] CreateServiceRegisterEntryDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var created = await service.CreateAsync(dto);
            return CreatedAtAction(
                nameof(GetById),
                new { id = created.EntryId },
                new { success = true, message = "Entry saved successfully", data = created });
        }

        /// <summary>
        /// Update only the status of an entry.
        /// </summary>
        [HttpPatch("{id:int}/status")]
        public async Task<ActionResult> UpdateStatus(int id, [FromBody] PatchServiceRegisterEntryStatusDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            try
            {
                var updated = await service.UpdateStatusAsync(id, dto);
                if (!updated)
                    return NotFound(new { success = false, message = "Entry not found" });

                return Ok(new { success = true, message = "Status updated successfully" });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        /// <summary>
        /// Update an existing entry (replaces all field values and items).
        /// </summary>
        [HttpPut("{id:int}")]
        public async Task<ActionResult> Update(int id, [FromBody] UpdateServiceRegisterEntryDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var updated = await service.UpdateAsync(id, dto);
            if (!updated)
                return NotFound(new { success = false, message = "Entry not found" });

            return Ok(new { success = true, message = "Entry updated successfully" });
        }

        /// <summary>
        /// Delete an entry by ID (Administrator only).
        /// </summary>
        [HttpDelete("{id:int}")]
        [Authorize(Roles = "Administrator")]
        public async Task<ActionResult> Delete(int id)
        {
            var deleted = await service.DeleteAsync(id);
            if (!deleted)
                return NotFound(new { success = false, message = "Entry not found" });

            return Ok(new { success = true, message = "Entry deleted successfully" });
        }

        /// <summary>
        /// Get the invoice previously generated for this entry.
        /// Returns 404 if the entry does not exist or no invoice has been generated yet.
        /// </summary>
        [HttpGet("{entryId:int}/invoice")]
        public async Task<ActionResult> GetInvoice(int entryId)
        {
            var (found, invoiceGenerated, invoice) = await posService.GetInvoiceForServiceEntryAsync(entryId);

            if (!found)
                return NotFound(new { success = false, message = "Entry not found." });

            if (!invoiceGenerated)
                return NotFound(new { success = false, message = "No invoice has been generated for this entry." });

            return Ok(invoice);
        }

        /// <summary>
        /// Generate a sales invoice from an existing service register entry.
        /// Returns the same response shape as GET /api/Pos/sale/{billNo}.
        /// Returns 400 if the entry does not exist or invoice was already generated.
        /// </summary>
        [HttpPost("{entryId:int}/generate-invoice")]
        public async Task<ActionResult> GenerateInvoice(int entryId, [FromBody] GenerateInvoiceFromEntryDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            try
            {
                var result = await posService.GenerateInvoiceFromEntryAsync(entryId, dto);
                if (result == null)
                    return StatusCode(500, new { success = false, message = "Invoice generation failed." });

                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }
    }
}
