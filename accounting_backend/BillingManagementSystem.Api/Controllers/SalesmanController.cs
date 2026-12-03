using BillingManagementSystem.Application.Dtos.Saleman;
using BillingManagementSystem.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class SalesmanController(ISalesmanService service) : ControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<IEnumerable<SalesmanDto>>> GetAll()
        {
            var salesmen = await service.GetAllAsync();
            return Ok(salesmen);
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<SalesmanDto>> GetById(int id)
        {
            var salesman = await service.GetByIdAsync(id);
            if (salesman == null) return NotFound();

            return Ok(salesman);
        }

        [HttpPost]
        public async Task<ActionResult> Create(CreateSalesmanDto dto)
        {
            var created = await service.CreateAsync(dto);
            return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
        }

        [HttpPut("{id}")]
        public async Task<ActionResult> Update(int id, UpdateSalesmanDto dto)
        {
            var updated = await service.UpdateAsync(id, dto);
            if (!updated) return NotFound();
            return NoContent();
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
