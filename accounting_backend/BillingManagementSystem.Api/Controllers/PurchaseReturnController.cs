using BillingManagementSystem.Application.Dtos.PurchaseReturn;
using BillingManagementSystem.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class PurchaseReturnController(IPurchaseReturnService service) : ControllerBase
    {
        [HttpGet]
        public async Task<ActionResult> GetAll([FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        {
            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 20;
            if (pageSize > 100) pageSize = 100;

            var result = await service.GetAllAsync(page, pageSize);
            return Ok(result);
        }

        /// <summary>
        /// Search purchase returns by return number or vendor name with pagination
        /// </summary>
        [HttpGet("search")]
        public async Task<ActionResult> Search([FromQuery] string search, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        {
            if (string.IsNullOrWhiteSpace(search))
                return BadRequest(new { Message = "Search term is required." });

            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 20;
            if (pageSize > 100) pageSize = 100;

            var result = await service.GetAllAsync(page, pageSize, search);
            return Ok(result);
        }

        /// <summary>
        /// Filter purchase returns by vendorId, branchId, returnNumber, returnDate (all optional) with pagination
        /// </summary>
        [HttpGet("filter")]
        public async Task<ActionResult> Filter(
            [FromQuery] int? vendorId = null,
            [FromQuery] int? branchId = null,
            [FromQuery] string? returnNumber = null,
            [FromQuery] DateTime? returnDate = null,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 20;
            if (pageSize > 100) pageSize = 100;

            var result = await service.FilterAsync(page, pageSize, vendorId, branchId, returnNumber, returnDate);
            return Ok(result);
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<PurchaseReturnDto>> GetById(int id)
        {
            var purchaseReturn = await service.GetByIdAsync(id);
            if (purchaseReturn == null) return NotFound();
            return Ok(purchaseReturn);
        }

        [HttpGet("return-number/{returnNumber}")]
        public async Task<ActionResult<PurchaseReturnDto>> GetByReturnNumber(string returnNumber)
        {
            var purchaseReturn = await service.GetByReturnNumberAsync(returnNumber);
            if (purchaseReturn == null) return NotFound();
            return Ok(purchaseReturn);
        }

        [HttpGet("purchase/{purchaseId}")]
        public async Task<ActionResult<IEnumerable<PurchaseReturnDto>>> GetByPurchase(int purchaseId)
            => Ok(await service.GetByPurchaseIdAsync(purchaseId));

        [HttpGet("vendor/{vendorId}")]
        public async Task<ActionResult<IEnumerable<PurchaseReturnDto>>> GetByVendor(int vendorId)
            => Ok(await service.GetByVendorIdAsync(vendorId));

        [HttpGet("date-range")]
        public async Task<ActionResult<IEnumerable<PurchaseReturnDto>>> GetByDateRange(
            [FromQuery] DateTime startDate,
            [FromQuery] DateTime endDate)
            => Ok(await service.GetByDateRangeAsync(startDate, endDate));

        [HttpPost]
        public async Task<ActionResult<PurchaseReturnDto>> Create(CreatePurchaseReturnDto dto)
        {
            try
            {
                var created = await service.CreateAsync(dto);
                return CreatedAtAction(nameof(GetById), new { id = created.PurchaseReturnId }, created);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpPut("{id}")]
        public async Task<ActionResult> Update(int id, UpdatePurchaseReturnDto dto)
        {
            try
            {
                var updated = await service.UpdateAsync(id, dto);
                if (!updated) return NotFound();
                var pr = await service.GetByIdAsync(id);
                return Ok(new { Message = "Purchase return updated successfully", ReturnNumber = pr?.ReturnNumber ?? "" });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpDelete("{id}")]
        public async Task<ActionResult> Delete(int id)
        {
            var pr = await service.GetByIdAsync(id);
            var deleted = await service.DeleteAsync(id);
            if (!deleted) return NotFound();
            return Ok(new { Message = "Purchase return deleted successfully", ReturnNumber = pr?.ReturnNumber ?? "" });
        }

        [HttpDelete("{returnId}/items/{itemId}")]
        public async Task<ActionResult> DeleteItem(int returnId, int itemId)
        {
            try
            {
                var deleted = await service.DeleteItemAsync(returnId, itemId);
                if (!deleted) return NotFound();
                return NoContent();
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpPut("{returnId}/items/{itemId}")]
        public async Task<ActionResult> UpdateItem(int returnId, int itemId, UpdatePurchaseReturnItemDto dto)
        {
            try
            {
                var updated = await service.UpdateItemAsync(returnId, itemId, dto);
                if (!updated) return NotFound();
                return NoContent();
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }
    }
}
