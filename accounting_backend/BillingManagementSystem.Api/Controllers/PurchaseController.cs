using BillingManagementSystem.Application.Dtos.Purchase;
using BillingManagementSystem.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class PurchaseController(IPurchaseService service) : ControllerBase
    {
        [HttpGet]
        public async Task<ActionResult> GetAll([FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        {
            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 20;
            if (pageSize > 100) pageSize = 100;

            var result = await service.GetAllAsync(page, pageSize, purchaseType: "purchase");
            return Ok(result);
        }

        /// <summary>
        /// Search purchases by invoice number or vendor name with pagination
        /// </summary>
        [HttpGet("search")]
        public async Task<ActionResult> Search([FromQuery] string search, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        {
            if (string.IsNullOrWhiteSpace(search))
                return BadRequest(new { Message = "Search term is required." });

            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 20;
            if (pageSize > 100) pageSize = 100;

            var result = await service.GetAllAsync(page, pageSize, search, purchaseType: "purchase");
            return Ok(result);
        }

        /// <summary>
        /// Filter purchases by vendorId, branchId, invoiceNumber, invoiceDate (all optional) with pagination
        /// </summary>
        [HttpGet("filter")]
        public async Task<ActionResult> Filter(
            [FromQuery] int? vendorId = null,
            [FromQuery] int? branchId = null,
            [FromQuery] string? invoiceNumber = null,
            [FromQuery] DateTime? invoiceDate = null,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 20;
            if (pageSize > 100) pageSize = 100;

            var result = await service.FilterAsync(page, pageSize, vendorId, branchId, invoiceNumber, invoiceDate);
            return Ok(result);
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<PurchaseHeaderDto>> GetById(int id)
        {
            var purchase = await service.GetByIdAsync(id);
            if (purchase == null) return NotFound();
            return Ok(purchase);
        }

        [HttpGet("invoice/{invoiceNumber}")]
        public async Task<ActionResult<PurchaseHeaderDto>> GetByInvoiceNumber(string invoiceNumber)
        {
            var purchase = await service.GetByInvoiceNumberAsync(invoiceNumber);
            if (purchase == null) return NotFound();
            return Ok(purchase);
        }

        [HttpGet("vendor/{vendorId}")]
        public async Task<ActionResult<IEnumerable<PurchaseHeaderDto>>> GetByVendor(int vendorId)
            => Ok(await service.GetByVendorIdAsync(vendorId));

        [HttpGet("date-range")]
        public async Task<ActionResult<IEnumerable<PurchaseHeaderDto>>> GetByDateRange(
            [FromQuery] DateTime startDate,
            [FromQuery] DateTime endDate)
            => Ok(await service.GetByDateRangeAsync(startDate, endDate));

        [HttpPost]
        public async Task<ActionResult<PurchaseHeaderDto>> Create(CreatePurchaseDto dto)
        {
            try
            {
                var created = await service.CreateAsync(dto);
                return CreatedAtAction(nameof(GetById), new { id = created.PurchaseId }, created);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpPut("{id}")]
        public async Task<ActionResult> Update(int id, UpdatePurchaseDto dto)
        {
            try
            {
                var updated = await service.UpdateAsync(id, dto);
                if (!updated) return NotFound();
                var purchase = await service.GetByIdAsync(id);
                return Ok(new { Message = "Purchase updated successfully", InvoiceNumber = purchase?.InvoiceNumber ?? "" });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpDelete("{id}")]
        public async Task<ActionResult> Delete(int id)
        {
            try
            {
                var purchase = await service.GetByIdAsync(id);
                var deleted = await service.DeleteAsync(id);
                if (!deleted) return NotFound(new { Message = "Purchase not found" });
                return Ok(new { Message = "Purchase deleted successfully", InvoiceNumber = purchase?.InvoiceNumber ?? "" });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpDelete("item/{purchaseItemId}")]
        public async Task<ActionResult> DeletePurchaseItem(int purchaseItemId)
        {
            try
            {
                var deleted = await service.DeletePurchaseItemAsync(purchaseItemId);
                if (!deleted) return NotFound(new { Message = "Purchase item not found" });
                return Ok(new { Message = "Purchase item deleted successfully" });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpPut("item/{purchaseItemId}")]
        public async Task<ActionResult> UpdatePurchaseItem(int purchaseItemId, [FromBody] UpdatePurchaseItemRequest request)
        {
            try
            {
                var updated = await service.UpdatePurchaseItemAsync(purchaseItemId, request.Quantity, request.Rate);
                if (!updated) return NotFound(new { Message = "Purchase item not found" });
                return Ok(new { Message = "Purchase item updated successfully" });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpPost("{id}/send-email")]
        public async Task<ActionResult> SendPurchaseOrderEmail(int id)
        {
            try
            {
                var sent = await service.SendPurchaseOrderEmailAsync(id);
                if (!sent)
                    return BadRequest(new { Message = "Failed to send email. Please check your email configuration." });
                return Ok(new { Message = "Purchase order email sent successfully." });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Message = $"An error occurred: {ex.Message}" });
            }
        }

        [HttpGet("day-book")]
        public async Task<ActionResult<PurchaseDayBookResponseDto>> GetPurchaseDayBook(
            [FromQuery] int? vendorId,
            [FromQuery] int? branchId,
            [FromQuery] DateTime fromDate,
            [FromQuery] DateTime toDate,
            [FromQuery] string? purchaseType = "all")
        {
            var request = new PurchaseDayBookRequestDto
            {
                VendorId = vendorId,
                BranchId = branchId,
                FromDate = fromDate,
                ToDate = toDate,
                PurchaseType = purchaseType
            };
            
            var result = await service.GetPurchaseDayBookAsync(request);
            return Ok(result);
        }

        [HttpGet("item-details")]
        public async Task<ActionResult<PurchaseItemDetailsResponseDto>> GetPurchaseItemDetails(
            [FromQuery] int? branchId,
            [FromQuery] int? itemId,
            [FromQuery] int? vendorId,
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] string? purchaseType = "all")
        {
            var request = new PurchaseItemDetailsRequestDto
            {
                BranchId = branchId,
                ItemId = itemId,
                VendorId = vendorId,
                FromDate = fromDate,
                ToDate = toDate,
                PurchaseType = purchaseType
            };
            
            var result = await service.GetPurchaseItemDetailsAsync(request);
            return Ok(result);
        }

        [HttpGet("category-details")]
        public async Task<ActionResult<PurchaseCategoryDetailsResponseDto>> GetPurchaseCategoryDetails(
            [FromQuery] int? branchId,
            [FromQuery] int? categoryId,
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] string? purchaseType = "all")
        {
            var request = new PurchaseCategoryDetailsRequestDto
            {
                BranchId = branchId,
                CategoryId = categoryId,
                FromDate = fromDate,
                ToDate = toDate,
                PurchaseType = purchaseType
            };
            
            var result = await service.GetPurchaseCategoryDetailsAsync(request);
            return Ok(result);
        }

        [HttpGet("manufacturer-details")]
        public async Task<ActionResult<PurchaseManufacturerDetailsResponseDto>> GetPurchaseManufacturerDetails(
            [FromQuery] int? branchId,
            [FromQuery] int? manufacturerId,
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] string? purchaseType = "all")
        {
            var request = new PurchaseManufacturerDetailsRequestDto
            {
                BranchId = branchId,
                ManufacturerId = manufacturerId,
                FromDate = fromDate,
                ToDate = toDate,
                PurchaseType = purchaseType
            };
            
            var result = await service.GetPurchaseManufacturerDetailsAsync(request);
            return Ok(result);
        }
    }

    public class UpdatePurchaseItemRequest
    {
        public decimal Quantity { get; set; }
        public decimal Rate { get; set; }
    }
}
