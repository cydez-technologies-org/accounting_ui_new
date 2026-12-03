using BillingManagementSystem.Application.Dtos.UserModule;
using BillingManagementSystem.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class UserModuleController : ControllerBase
    {
        private readonly UserModuleService _userModuleService;

        public UserModuleController(UserModuleService userModuleService)
        {
            _userModuleService = userModuleService;
        }

        /// <summary>
        /// Get modules assigned to the current user (userId and storeId from JWT)
        /// </summary>
        [HttpGet]
        public async Task<ActionResult<IEnumerable<UserModuleDto>>> GetMyModules()
        {
            var userId = GetUserId();
            var storeId = GetStoreId();

            if (string.IsNullOrEmpty(userId))
                return BadRequest(new { message = "User ID not found in token" });

            if (storeId == null)
                return BadRequest(new { message = "Store ID not found in token" });

            var modules = await _userModuleService.GetUserModulesAsync(userId, storeId.Value);
            return Ok(modules);
        }

        /// <summary>
        /// Get all modules assigned to a specific store
        /// </summary>
        [HttpGet("store/{storeId}")]
        public async Task<ActionResult<IEnumerable<UserModuleDto>>> GetByStore(int storeId)
        {
            var modules = await _userModuleService.GetModulesByStoreIdAsync(storeId);
            return Ok(modules);
        }

        /// <summary>
        /// Assign a module to the current user (userId and storeId from JWT)
        /// </summary>
        [HttpPost]
        public async Task<ActionResult<UserModuleDto>> AssignModule([FromBody] CreateUserModuleDto dto)
        {
            var userId = GetUserId();
            var storeId = GetStoreId();

            if (string.IsNullOrEmpty(userId))
                return BadRequest(new { message = "User ID not found in token" });

            if (storeId == null)
                return BadRequest(new { message = "Store ID not found in token" });

            try
            {
                var created = await _userModuleService.AssignModuleAsync(dto, userId, storeId.Value);
                return CreatedAtAction(nameof(GetMyModules), null, created);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        /// <summary>
        /// Remove a module assignment by ID
        /// </summary>
        [HttpDelete("{id}")]
        public async Task<ActionResult> RemoveModule(int id)
        {
            var userId = GetUserId();
            var storeId = GetStoreId();

            if (string.IsNullOrEmpty(userId))
                return BadRequest(new { message = "User ID not found in token" });

            if (storeId == null)
                return BadRequest(new { message = "Store ID not found in token" });

            var deleted = await _userModuleService.RemoveModuleAsync(id, userId, storeId.Value);
            if (!deleted)
                return NotFound(new { message = $"User module assignment with ID {id} not found" });

            return NoContent();
        }

        private string? GetUserId()
        {
            return User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        }

        private int? GetStoreId()
        {
            var storeIdClaim = User.FindFirst("StoreId")?.Value;
            return int.TryParse(storeIdClaim, out var storeId) ? storeId : null;
        }
    }
}
