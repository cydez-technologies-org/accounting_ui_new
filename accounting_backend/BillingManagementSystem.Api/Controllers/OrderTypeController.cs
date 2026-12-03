using BillingManagementSystem.Application.Dtos.OrderType;
using BillingManagementSystem.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class OrderTypeController(IOrderTypeService service) : ControllerBase
    {
        /// <summary>
        /// Get all KOT order types for the current store.
        /// Auto-seeds defaults (Dine In, Dine In AC, Parcel, Takeaway, Delivery) if none exist.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var result = await service.GetAllAsync();
            return Ok(result);
        }

        /// <summary>
        /// Get a specific order type by ID
        /// </summary>
        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            var result = await service.GetByIdAsync(id);
            if (result == null)
                return NotFound(new { Message = "Order type not found." });
            return Ok(result);
        }

        /// <summary>
        /// Create a new KOT order type
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> Create(CreateOrderTypeDto dto)
        {
            try
            {
                var result = await service.CreateAsync(dto);
                return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
            }
            catch (InvalidOperationException ex)
            {
                return Conflict(new { Message = ex.Message });
            }
        }

        /// <summary>
        /// Update an existing KOT order type
        /// </summary>
        [HttpPut("{id}")]
        public async Task<IActionResult> Update(int id, UpdateOrderTypeDto dto)
        {
            try
            {
                var updated = await service.UpdateAsync(id, dto);
                if (!updated)
                    return NotFound(new { Message = "Order type not found." });
                return Ok(new { Message = "Order type updated successfully." });
            }
            catch (InvalidOperationException ex)
            {
                return Conflict(new { Message = ex.Message });
            }
        }

        /// <summary>
        /// Delete a KOT order type
        /// </summary>
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            var deleted = await service.DeleteAsync(id);
            if (!deleted)
                return NotFound(new { Message = "Order type not found." });
            return Ok(new { Message = "Order type deleted successfully." });
        }

        /// <summary>
        /// Re-seed default order types (only adds if none exist)
        /// </summary>
        [HttpPost("seed")]
        public async Task<IActionResult> Seed()
        {
            await service.SeedDefaultOrderTypesAsync();
            return Ok(new { Message = "Default order types seeded successfully." });
        }
    }
}
