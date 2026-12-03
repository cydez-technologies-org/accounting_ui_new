using BillingManagementSystem.Application.Dtos.ServiceRegisterTemplate;
using BillingManagementSystem.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class ServiceRegisterTemplateController(IServiceRegisterTemplateService service) : ControllerBase
    {
        /// <summary>
        /// Get all templates (summary list) for the current store.
        /// </summary>
        [HttpGet]
        public async Task<ActionResult<IEnumerable<ServiceRegisterTemplateSummaryDto>>> GetAll()
        {
            var templates = await service.GetAllAsync();
            return Ok(templates);
        }

        /// <summary>
        /// Get a single template with full headers and fields by ID.
        /// </summary>
        [HttpGet("{id:int}")]
        public async Task<ActionResult<ServiceRegisterTemplateDto>> GetById(int id)
        {
            var template = await service.GetByIdAsync(id);
            if (template == null)
                return NotFound(new { success = false, message = "Template not found" });

            return Ok(template);
        }

        /// <summary>
        /// Create a new Service Register Template with headers and fields.
        /// </summary>
        [HttpPost]
        [Authorize(Roles = "Administrator")]
        public async Task<ActionResult> Create([FromBody] CreateServiceRegisterTemplateDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            try
            {
                var created = await service.CreateAsync(dto);
                return CreatedAtAction(
                    nameof(GetById),
                    new { id = created.TemplateId },
                    new { success = true, message = "Template created successfully", data = created });
            }
            catch (InvalidOperationException ex)
            {
                return Conflict(new { success = false, message = ex.Message });
            }
        }

        /// <summary>
        /// Update an existing template (replaces all headers and fields).
        /// </summary>
        [HttpPut("{id:int}")]
        [Authorize(Roles = "Administrator")]
        public async Task<ActionResult> Update(int id, [FromBody] UpdateServiceRegisterTemplateDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            try
            {
                var updated = await service.UpdateAsync(id, dto);
                if (!updated)
                    return NotFound(new { success = false, message = "Template not found" });

                return Ok(new { success = true, message = "Template updated successfully" });
            }
            catch (InvalidOperationException ex)
            {
                return Conflict(new { success = false, message = ex.Message });
            }
        }

        /// <summary>
        /// Delete a template and all its headers and fields.
        /// </summary>
        [HttpDelete("{id:int}")]
        [Authorize(Roles = "Administrator")]
        public async Task<ActionResult> Delete(int id)
        {
            var deleted = await service.DeleteAsync(id);
            if (!deleted)
                return NotFound(new { success = false, message = "Template not found" });

            return Ok(new { success = true, message = "Template deleted successfully" });
        }
    }
}
