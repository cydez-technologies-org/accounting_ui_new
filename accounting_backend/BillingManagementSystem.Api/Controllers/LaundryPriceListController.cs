using BillingManagementSystem.Application.Dtos.LaundryPriceList;
using BillingManagementSystem.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class LaundryPriceListController(ILaundryPriceListService service) : ControllerBase
    {
        [HttpPost]
        public async Task<ActionResult<LaundryPriceListDto>> Create([FromBody] CreateLaundryPriceListDto dto)
        {
            var created = await service.CreateAsync(dto);
            return CreatedAtAction(nameof(GetByBranch), new { branchId = created.BranchId }, created);
        }

        [HttpGet]
        public async Task<ActionResult<List<LaundryPriceListDto>>> GetByBranch([FromQuery] int branchId)
        {
            var result = await service.GetByBranchAsync(branchId);
            return Ok(result);
        }

        [HttpGet("names")]
        public async Task<ActionResult<List<LaundryPriceListNameDto>>> GetPriceListNames([FromQuery] int branchId)
        {
            var result = await service.GetPriceListNamesAsync(branchId);
            return Ok(result);
        }

        [HttpDelete("{id}")]
        public async Task<ActionResult> Delete(int id)
        {
            var deleted = await service.DeleteAsync(id);
            if (!deleted) return NotFound();
            return NoContent();
        }
    }
}
