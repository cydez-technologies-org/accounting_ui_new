using BillingManagementSystem.Application.Dtos.Channel;
using BillingManagementSystem.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class ChannelController(IChannelService service) : ControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<IEnumerable<ChannelDto>>> GetAll()
        {
            var channels = await service.GetAllAsync();
            return Ok(channels);
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<ChannelDto>> GetById(int id)
        {
            var channel = await service.GetByIdAsync(id);
            if (channel == null) return NotFound();
            return Ok(channel);
        }

        [HttpPost]
        public async Task<ActionResult> Create(CreateChannelDto dto)
        {
            try
            {
                var created = await service.CreateAsync(dto);
                return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        [HttpPut("{id}")]
        public async Task<ActionResult> Update(int id, UpdateChannelDto dto)
        {
            try
            {
                var updated = await service.UpdateAsync(id, dto);
                if (!updated) return NotFound();
                return NoContent();
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        [HttpDelete("{id}")]
        public async Task<ActionResult> Delete(int id)
        {
            var deleted = await service.DeleteAsync(id);
            if (!deleted) return NotFound();
            return Ok(new { message = "Channel Deleted Successfully." });
        }
    }
}
