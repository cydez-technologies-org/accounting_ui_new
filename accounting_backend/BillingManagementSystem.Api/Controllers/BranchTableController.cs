using BillingManagementSystem.Application.Dtos.BranchTable;
using BillingManagementSystem.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class BranchTableController : ControllerBase
    {
        private readonly BranchTableService _branchTableService;

        public BranchTableController(BranchTableService branchTableService)
        {
            _branchTableService = branchTableService;
        }

        /// <summary>
        /// Get all tables for a branch by branchId
        /// </summary>
        [HttpGet("{branchId}")]
        public async Task<ActionResult<BranchTableListDto>> GetByBranchId(int branchId)
        {
            var result = await _branchTableService.GetTablesByBranchIdAsync(branchId);
            if (result == null)
                return NotFound(new { message = $"Branch with ID {branchId} not found" });

            return Ok(result);
        }

        /// <summary>
        /// Update tableNo and/or tableType for a specific table
        /// </summary>
        [HttpPatch("{id}")]
        public async Task<ActionResult<BranchTableDto>> Update(int id, [FromBody] UpdateBranchTableDto dto)
        {
            var result = await _branchTableService.UpdateTableAsync(id, dto);
            if (result == null)
                return NotFound(new { message = $"Table with ID {id} not found" });

            return Ok(result);
        }
    }
}
