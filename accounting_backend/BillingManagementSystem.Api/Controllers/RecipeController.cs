using BillingManagementSystem.Application.Dtos.Recipe;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Infrastructure;
using BillingManagementSystem.Infrastructure.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class RecipeController(IRecipeService service, ApplicationDbContext db, BillingManagementSystem.Domain.Interfaces.ITenantService tenantService) : ControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<IEnumerable<RecipeDto>>> GetAll([FromQuery] int? branchId = null)
        {
            var result = await service.GetAllAsync(branchId);
            return Ok(result);
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<RecipeDto>> GetById(int id)
        {
            var recipe = await service.GetByIdAsync(id);
            if (recipe == null) return NotFound();
            return Ok(recipe);
        }

        [HttpGet("by-item/{itemId}")]
        public async Task<ActionResult<RecipeDto>> GetByItemId(int itemId, [FromQuery] int? variantId = null)
        {
            var recipe = await service.GetByItemIdAsync(itemId, variantId);
            if (recipe == null) return NotFound();
            return Ok(recipe);
        }

        [HttpGet("by-item/{itemId}/all")]
        public async Task<ActionResult<IEnumerable<RecipeDto>>> GetByItemIdAllVariants(int itemId)
        {
            var recipes = await service.GetByItemIdAllVariantsAsync(itemId);
            return Ok(recipes);
        }

        [HttpPost]
        public async Task<ActionResult<RecipeDto>> Create([FromBody] CreateRecipeDto dto)
        {
            try
            {
                var result = await service.CreateAsync(dto);
                return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
            }
            catch (InvalidOperationException ex)
            {
                return Conflict(new { message = ex.Message });
            }
        }

        [HttpPut("{id}")]
        public async Task<ActionResult<RecipeDto>> Update(int id, [FromBody] UpdateRecipeDto dto)
        {
            try
            {
                var result = await service.UpdateAsync(id, dto);
                return Ok(result);
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { message = ex.Message });
            }
        }

        [HttpDelete("{id}")]
        public async Task<ActionResult> Delete(int id)
        {
            try
            {
                await service.DeleteAsync(id);
                return NoContent();
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { message = ex.Message });
            }
        }

        [HttpPut("update-purchase-rate")]
        public async Task<ActionResult> UpdatePurchaseRate([FromBody] UpdatePurchaseRateDto dto)
        {
            var item = await db.Items
                .FilterByTenant(tenantService)
                .FirstOrDefaultAsync(i => i.Id == dto.ItemId);
            if (item == null) return NotFound(new { message = "Item not found" });

            if (dto.VariantId.HasValue)
            {
                var variant = await db.ItemVariants
                    .FirstOrDefaultAsync(v => v.Id == dto.VariantId.Value && v.ItemId == dto.ItemId);
                if (variant == null) return NotFound(new { message = "Variant not found" });
                variant.PurchaseRate = dto.PurchaseRate;
            }
            else
            {
                item.PurchaseRate = dto.PurchaseRate;
            }

            await db.SaveChangesAsync();
            return Ok(new { message = "Purchase rate updated" });
        }

        [HttpPost("recalculate/{rawItemId}")]
        public async Task<ActionResult> RecalculateCosts(int rawItemId)
        {
            await service.RecalculateCostsForRawItemAsync(rawItemId);
            return Ok(new { message = "Recipes recalculated" });
        }
    }
    //Recipes recalculated
}
