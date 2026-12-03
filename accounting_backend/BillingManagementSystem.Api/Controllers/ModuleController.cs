using BillingManagementSystem.Application.Dtos.Module;
using BillingManagementSystem.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class ModuleController : ControllerBase
    {
        private readonly ModuleService _moduleService;

        public ModuleController(ModuleService moduleService)
        {
            _moduleService = moduleService;
        }

        /// <summary>
        /// Get all modules
        /// </summary>
        [HttpGet]
        public async Task<ActionResult<IEnumerable<ModuleDto>>> GetAll()
        {
            var modules = await _moduleService.GetAllModulesAsync();
            return Ok(modules);
        }

        /// <summary>
        /// Get module by ID
        /// </summary>
        [HttpGet("{id}")]
        public async Task<ActionResult<ModuleDto>> GetById(int id)
        {
            var module = await _moduleService.GetModuleByIdAsync(id);
            if (module == null)
                return NotFound(new { message = $"Module with ID {id} not found" });

            return Ok(module);
        }

        /// <summary>
        /// Search modules by query
        /// </summary>
        [HttpGet("search")]
        public async Task<ActionResult<IEnumerable<ModuleDto>>> Search([FromQuery] string query)
        {
            var modules = await _moduleService.SearchModulesAsync(query);
            return Ok(modules);
        }

        /// <summary>
        /// Create a new module
        /// </summary>
        [HttpPost]
        public async Task<ActionResult<ModuleDto>> Create([FromBody] CreateModuleDto dto)
        {
            try
            {
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                var created = await _moduleService.CreateModuleAsync(dto, userId);
                return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        /// <summary>
        /// Update an existing module
        /// </summary>
        [HttpPut("{id}")]
        public async Task<ActionResult<ModuleDto>> Update(int id, [FromBody] UpdateModuleDto dto)
        {
            try
            {
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                var updated = await _moduleService.UpdateModuleAsync(id, dto, userId);

                if (updated == null)
                    return NotFound(new { message = $"Module with ID {id} not found" });

                return Ok(updated);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        /// <summary>
        /// Delete a module
        /// </summary>
        [HttpDelete("{id}")]
        public async Task<ActionResult> Delete(int id)
        {
            var deleted = await _moduleService.DeleteModuleAsync(id);
            if (!deleted)
                return NotFound(new { message = $"Module with ID {id} not found" });

            return NoContent();
        }
    }
}
