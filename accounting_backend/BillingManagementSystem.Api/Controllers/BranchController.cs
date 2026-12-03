using BillingManagementSystem.Application.Dtos.Branch;
using BillingManagementSystem.Application.Dtos.Common;
using BillingManagementSystem.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class BranchController(IBranchService service) : ControllerBase
    {
        [Authorize]
        [HttpGet]
        public async Task<ActionResult> GetAll()
        {
            var userId = User.FindFirst("UserId")?.Value;
            var branchIdClaim = User.FindFirst("BranchId")?.Value;
            
            if (string.IsNullOrEmpty(userId))
                return Unauthorized(new { message = "User ID not found in token" });

            if (string.IsNullOrEmpty(branchIdClaim) || branchIdClaim == "null")
            {
                // Administrator - branchId is null, return all branches under userId
                var branches = await service.GetByAdminIdAsync(userId);
                return Ok(new { branchId = (int?)null, branches });
            }
            else
            {
                // Staff - branchId is not null, return specific branch
                if (int.TryParse(branchIdClaim, out int branchId))
                {
                    var branch = await service.GetByIdAsync(branchId);
                    if (branch == null)
                        return NotFound(new { message = "Branch not found" });
                    return Ok(new { branchId, branch = new[] { branch } });
                }
                return BadRequest(new { message = "Invalid branchId in token" });
            }
        }

        [Authorize]
        [HttpGet("list")]
        public async Task<ActionResult> GetBranchesByUser([FromQuery] int? branchId)
        {
            var userId = User.FindFirst("UserId")?.Value;
            
            if (string.IsNullOrEmpty(userId))
                return Unauthorized(new { message = "User ID not found in token" });

            if (branchId == null)
            {
                // Administrator - list all branches under userId
                var branches = await service.GetByAdminIdAsync(userId);
                return Ok(new { branchId, branches });
            }
            else
            {
                // Staff - get specific branch details
                var branch = await service.GetByIdAsync(branchId.Value);
                if (branch == null)
                    return NotFound(new { message = "Branch not found" });
                return Ok(new { branchId, branch });
            }
        }

        [Authorize]
        [HttpGet("{id}")]
        public async Task<ActionResult<BranchDto>> GetById(int id)
        {
            var branch = await service.GetByIdAsync(id);
            if (branch == null) return NotFound();
            return Ok(branch);
        }

        [Authorize]
        [HttpGet("adminId/{adminId}")]
        public async Task<ActionResult<IEnumerable<BranchDto>>> GetByAdminId(string adminId)
        {
            var branches = await service.GetByAdminIdAsync(adminId);
            return Ok(branches);
        }

        [HttpPost]
        public async Task<ActionResult> Create(CreateBranchDto dto)
        {
            var created = await service.CreateAsync(dto);
            return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
        }

        [HttpPost("bulk")]
        public async Task<ActionResult> CreateMultiple(CreateMultipleBranchesDto dto)
        {
            var created = new List<BranchDto>();
            foreach (var branch in dto.Branches)
            {
                var createDto = new CreateBranchDto
                {
                    StoreId = dto.StoreId,
                    AdminId = dto.AdminId,
                    BranchName = branch.BranchName,
                    Status = branch.Status,
                    Address = branch.Address,
                    State = branch.State,
                    Pincode = branch.Pincode,
                    RegionalLanguage = branch.RegionalLanguage,
                    InvoicePrefix = branch.InvoicePrefix,
                    InvoiceLastNumber = branch.InvoiceLastNumber
                };
                var branchDto = await service.CreateAsync(createDto);
                created.Add(branchDto);
            }
            return Ok(new { message = $"{created.Count} branches created successfully", branches = created });
        }

        [Authorize]
        [HttpPut("bulk")]
        public async Task<ActionResult> UpdateMultiple(UpdateMultipleBranchesDto dto)
        {
            if (dto.Branches == null || dto.Branches.Count == 0)
            {
                return BadRequest(new { message = "No branches provided for update" });
            }

            var updated = await service.UpdateMultipleAsync(dto);
            return Ok(new { message = $"{updated.Count()} branches updated successfully", branches = updated });
        }

        [Authorize]
        [HttpPut("{id}")]
        public async Task<ActionResult> Update(int id, UpdateBranchDto dto)
        {
            var updated = await service.UpdateAsync(id, dto);
            if (!updated) return NotFound(new ApiResponse(false, "Branch not found"));
            return Ok(new ApiResponse(true, "Branch updated successfully"));
        }

        [Authorize]
        [HttpDelete("{id}")]
        public async Task<ActionResult> Delete(int id)
        {
            var deleted = await service.DeleteAsync(id);
            if (!deleted) return NotFound(new ApiResponse(false, "Branch not found"));
            return Ok(new ApiResponse(true, "Branch deleted successfully"));
        }
    }
}
