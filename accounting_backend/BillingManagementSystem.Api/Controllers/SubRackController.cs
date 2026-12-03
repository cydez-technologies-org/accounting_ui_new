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
    public class SubRackController : ControllerBase
    {
        private readonly ISubRackService _service;

        public SubRackController(ISubRackService service)
        {
            _service = service;
        }

        [HttpGet]
        public async Task<ActionResult<List<SubRackDto>>> GetAll()
        {
            var result = await _service.GetAllAsync();
            return Ok(result);
        }

        [HttpGet("{subRackId:int}")]
        public async Task<ActionResult<SubRackDto>> GetById(int subRackId)
        {
            var result = await _service.GetByIdAsync(subRackId);
            if (result == null)
                return NotFound();
            return Ok(result);
        }

        [HttpPost]
        public async Task<ActionResult<SubRackDto>> Create([FromBody] SaveSubRackDto dto)
        {
            var result = await _service.CreateAsync(dto);
            if (result == null)
                return BadRequest("The specified rackId does not exist.");
            return CreatedAtAction(nameof(GetById), new { subRackId = result.SubRackId }, result);
        }

        [HttpPut("{subRackId:int}")]
        public async Task<ActionResult<SubRackDto>> Update(int subRackId, [FromBody] SaveSubRackDto dto)
        {
            var result = await _service.UpdateAsync(subRackId, dto);
            if (result == null)
                return NotFound();
            return Ok(result);
        }

        [HttpDelete("{subRackId:int}")]
        public async Task<IActionResult> Delete(int subRackId)
        {
            var deleted = await _service.DeleteAsync(subRackId);
            if (!deleted)
                return NotFound();
            return NoContent();
        }
    }
}
