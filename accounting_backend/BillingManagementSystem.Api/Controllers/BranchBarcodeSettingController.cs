using BillingManagementSystem.Application.Dtos.BranchBarcodeSetting;
using BillingManagementSystem.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class BranchBarcodeSettingController(IBranchBarcodeSettingService service) : ControllerBase
    {
        [HttpGet("{branchId}")]
        public async Task<ActionResult<BranchBarcodeSettingDto>> GetByBranchId(int branchId)
        {
            var setting = await service.GetByBranchIdAsync(branchId);
            if (setting == null) return NotFound();
            return Ok(setting);
        }

        [HttpPut("{branchId}")]
        public async Task<ActionResult> Update(int branchId, UpdateBranchBarcodeSettingDto dto)
        {
            var updated = await service.UpdateAsync(branchId, dto);
            if (!updated) return NotFound();
            return NoContent();
        }
    }
}
