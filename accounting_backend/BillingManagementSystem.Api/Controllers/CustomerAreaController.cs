using BillingManagementSystem.Application.Dtos.CustomerArea;
using BillingManagementSystem.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class CustomerAreaController(ICustomerAreaService service) : ControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<IEnumerable<CustomerAreaDto>>> GetAll()
        {
            var areas = await service.GetAllAsync();
            return Ok(areas);
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<CustomerAreaDto>> GetById(int id)
        {
            var area = await service.GetByIdAsync(id);
            if (area == null) return NotFound();
            return Ok(area);
        }

        [HttpPost]
        public async Task<ActionResult> Create(CreateCustomerAreaDto dto)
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
        public async Task<ActionResult> Update(int id, UpdateCustomerAreaDto dto)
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
            return Ok(new { message = "Customer Area Deleted Successfully." });
        }
    }
}
