using BillingManagementSystem.Application.Dtos.Store;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class StoreSetupController(IStoreService service, ITenantService tenantService, ILogger<StoreSetupController> logger) : ControllerBase
    {
        [Authorize]
        [HttpGet]
        public async Task<ActionResult<IEnumerable<StoreDto>>> GetAll()
        {
            var items = await service.GetAllAsync();
            return Ok(items);
        }

        [Authorize]
        [HttpGet("{id}")]
        public async Task<ActionResult<StoreDto>> GetById(int id)
        {
            var item = await service.GetByIdAsync(id);
            if (item == null) return NotFound();

            return Ok(item);
        }

        [HttpPost]
        [Consumes("multipart/form-data")]
        public async Task<ActionResult> Create([FromForm] CreateStoreDto dto)
        {
            var created = await service.CreateAsync(dto);
            return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
        }

        /// <summary>
        /// Creates a store along with multiple branches in a single request
        /// </summary>
        [HttpPost("with-branches")]
        [Consumes("multipart/form-data")]
        public async Task<ActionResult<StoreWithBranchesResponseDto>> CreateWithBranches([FromForm] CreateStoreWithBranchesDto dto)
        {
            try
            {
                if (dto.Branches == null || dto.Branches.Count == 0)
                {
                    return BadRequest("At least one branch is required");
                }

                var result = await service.CreateWithBranchesAsync(dto);
                return Ok(result);
            }
            catch (InvalidOperationException ex)
            {
                logger.LogWarning(ex, "Validation error creating store with branches");
                return BadRequest(ex.Message);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error creating store with branches");
                return StatusCode(500, "Failed to create store with branches");
            }
        }

        [HttpPut("{id}")]
        [Consumes("multipart/form-data")]
        public async Task<ActionResult> Update(int id, [FromForm] UpdateStoreDto dto)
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

        /// <summary>
        /// Returns the tax types available for the current user's store based on its tax regime.
        /// GST regime → GST, IGST. VAT regime → VAT.
        /// </summary>
        [Authorize]
        [HttpGet("usertax")]
        [HttpGet("usertax/{storeId:int}")]
        public async Task<ActionResult> GetUserTax(int? storeId = null)
        {
            var effectiveStoreId = storeId ?? tenantService.GetCurrentStoreId();
            if (!effectiveStoreId.HasValue)
                return NotFound("Store not found for current user.");

            var store = await service.GetByIdAsync(effectiveStoreId.Value);
            if (store == null) return NotFound();

            var taxRegime = string.IsNullOrWhiteSpace(store.TaxRegime) ? "GST" : store.TaxRegime.Trim().ToUpperInvariant();
            var taxTypes = taxRegime == "VAT"
                ? new[] { "VAT" }
                : new[] { "GST", "IGST" };

            return Ok(new { taxRegime, taxTypes });
        }

        /// <summary>
        /// Returns the setup completion percentage based on store profile fields.
        /// </summary>
        [Authorize]
        [HttpGet("{id}/completion")]
        public async Task<ActionResult<StoreSetupCompletionDto>> GetCompletion(int id)
        {
            var store = await service.GetByIdAsync(id);
            if (store == null) return NotFound();

            var fields = new List<SetupFieldStatus>
            {
                new() { Name = "Store Name",     Completed = !string.IsNullOrWhiteSpace(store.StoreName) },
                new() { Name = "Business Type",  Completed = !string.IsNullOrWhiteSpace(store.BusinessType) },
                new() { Name = "Phone",          Completed = !string.IsNullOrWhiteSpace(store.Phone) },
                new() { Name = "Email",          Completed = !string.IsNullOrWhiteSpace(store.Email) },
                new() { Name = "Logo",           Completed = !string.IsNullOrWhiteSpace(store.Logo) }
            };

            var completed = fields.Count(f => f.Completed);

            return Ok(new StoreSetupCompletionDto
            {
                Percentage = (int)Math.Round((double)completed / fields.Count * 100),
                CompletedFields = completed,
                TotalFields = fields.Count,
                Fields = fields
            });
        }
    }
}
