using BillingManagementSystem.Application.Dtos.Manufacturer;
using BillingManagementSystem.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class ManufacturerController(IManufacturerService service) : ControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<IEnumerable<ManufacturerDto>>> GetAll()
        {
            var manufacturers = await service.GetAllAsync();
            return Ok(manufacturers);
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<ManufacturerDto>> GetById(int id)
        {
            var manufacturer = await service.GetByIdAsync(id);
            if (manufacturer == null) return NotFound();

            return Ok(manufacturer);
        }

        [HttpPost]
        public async Task<ActionResult> Create(CreateManufacturerDto dto)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }
            try
            {
                var created = await service.CreateAsync(dto);
                return CreatedAtAction(nameof(GetById), new { id = created.Id }, new { success = true, message = "Manufacturer created successfully", data = created });
            }
            catch (InvalidOperationException ex)
            {
                return Conflict(new { success = false, message = ex.Message });
            }
        }

        [HttpPut("{id}")]
        public async Task<ActionResult> Update(int id, UpdateManufacturerDto dto)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }
            try
            {
                var updated = await service.UpdateAsync(id, dto);
                if (!updated) return NotFound(new { success = false, message = "Manufacturer not found" });
                return Ok(new { success = true, message = "Manufacturer updated successfully" });
            }
            catch (InvalidOperationException ex)
            {
                return Conflict(new { success = false, message = ex.Message });
            }
        }

        [HttpDelete("{id}")]
        public async Task<ActionResult> Delete(int id)
        {
            var deleted = await service.DeleteAsync(id);
            if (!deleted) return NotFound(new { success = false, message = "Manufacturer not found" });

            return Ok(new { success = true, message = "Delete successfully" });
        }
    }
}
