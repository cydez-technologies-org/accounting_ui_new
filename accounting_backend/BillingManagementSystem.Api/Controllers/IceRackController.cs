using BillingManagementSystem.Application.Dtos.IceRack;
using BillingManagementSystem.Application.Dtos.SubRack;
using BillingManagementSystem.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    [Tags("Ice Production Management")]
    public class IceRackController : ControllerBase
    {
        private readonly IIceRackService _service;
        private readonly ISubRackService _subRackService;

        public IceRackController(IIceRackService service, ISubRackService subRackService)
        {
            _service = service;
            _subRackService = subRackService;
        }

        [HttpGet]
        public async Task<ActionResult<List<IceRackDto>>> GetAll([FromQuery] int? branchId)
        {
            var result = await _service.GetAllAsync(branchId);
            return Ok(result);
        }

        [HttpGet("{rackId:int}")]
        public async Task<ActionResult<IceRackDto>> GetById(int rackId)
        {
            var result = await _service.GetByIdAsync(rackId);
            if (result == null)
                return NotFound();
            return Ok(result);
        }

        [HttpGet("{rackId:int}/SubRacks")]
        public async Task<ActionResult<RackSubRacksDto>> GetSubRacks(int rackId)
        {
            var rack = await _service.GetByIdAsync(rackId);
            if (rack == null)
                return NotFound();

            var subRacks = await _subRackService.GetByRackIdAsync(rackId);
            return Ok(new RackSubRacksDto
            {
                RackId = rack.RackId,
                BranchId = rack.BranchId,
                RackName = rack.RackName,
                SubRackCount = subRacks.Count,
                SubRacks = subRacks
            });
        }

        [HttpPost]
        public async Task<ActionResult<IceRackDto>> Create([FromBody] SaveIceRackDto dto)
        {
            var result = await _service.CreateAsync(dto);
            return CreatedAtAction(nameof(GetById), new { rackId = result.RackId }, result);
        }

        [HttpPut("{rackId:int}")]
        public async Task<ActionResult<IceRackDto>> Update(int rackId, [FromBody] SaveIceRackDto dto)
        {
            var result = await _service.UpdateAsync(rackId, dto);
            if (result == null)
                return NotFound();
            return Ok(result);
        }

        [HttpDelete("{rackId:int}")]
        public async Task<IActionResult> Delete(int rackId)
        {
            var deleted = await _service.DeleteAsync(rackId);
            if (!deleted)
                return NotFound();
            return NoContent();
        }
    }
}
