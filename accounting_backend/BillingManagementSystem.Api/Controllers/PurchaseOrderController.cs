using BillingManagementSystem.Application.Dtos.Purchase;
using BillingManagementSystem.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class PurchaseOrderController : ControllerBase
    {
        private readonly IPurchaseOrderService _service;
        public PurchaseOrderController(IPurchaseOrderService service)
        {
            _service = service;
        }

        [HttpGet]
        public async Task<ActionResult> GetAll([FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        {
            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 20;
            if (pageSize > 100) pageSize = 100;

            var result = await _service.GetAllAsync(page, pageSize);
            return Ok(result);
        }

        /// <summary>
        /// Search purchase orders by order number or vendor name with pagination
        /// </summary>
        [HttpGet("search")]
        public async Task<ActionResult> Search([FromQuery] string search, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        {
            if (string.IsNullOrWhiteSpace(search))
                return BadRequest(new { Message = "Search term is required." });

            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 20;
            if (pageSize > 100) pageSize = 100;

            var result = await _service.GetAllAsync(page, pageSize, search);
            return Ok(result);
        }

        /// <summary>
        /// Filter purchase orders by vendorId, branchId, orderNumber, orderDate (all optional) with pagination
        /// </summary>
        [HttpGet("filter")]
        public async Task<ActionResult> Filter(
            [FromQuery] int? vendorId = null,
            [FromQuery] int? branchId = null,
            [FromQuery] string? orderNumber = null,
            [FromQuery] DateTime? orderDate = null,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 20;
            if (pageSize > 100) pageSize = 100;

            var result = await _service.FilterAsync(page, pageSize, vendorId, branchId, orderNumber, orderDate);
            return Ok(result);
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<PurchaseOrderHeaderDto>> GetById(int id)
        {
            var order = await _service.GetByIdAsync(id);
            if (order == null) return NotFound();
            return Ok(order);
        }

        [HttpPost]
        public async Task<ActionResult<PurchaseOrderHeaderDto>> Create(CreatePurchaseOrderDto dto)
        {
            try
            {
                var created = await _service.CreateAsync(dto);
                return CreatedAtAction(nameof(GetById), new { id = created.PurchaseOrderId }, created);
            }
            catch (System.ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> Update(int id, UpdatePurchaseOrderDto dto)
        {
            try
            {
                var updated = await _service.UpdateAsync(id, dto);
                if (updated == null) return NotFound();
                return Ok(new { Message = "Purchase order updated successfully.", Data = updated });
            }
            catch (System.ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            var order = await _service.GetByIdAsync(id);
            var result = await _service.DeleteAsync(id);
            if (!result) return NotFound();
            return Ok(new { Message = "Purchase order deleted successfully.", OrderNumber = order?.OrderNumber ?? "" });
        }

        [HttpDelete("item/{purchaseOrderItemId}")]
        public async Task<IActionResult> DeleteItem(int purchaseOrderItemId)
        {
            try
            {
                var result = await _service.DeleteItemAsync(purchaseOrderItemId);
                if (!result) return NotFound();
                return Ok(new { Message = "Purchase order item deleted successfully." });
            }
            catch (System.InvalidOperationException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        [HttpPost("{id}/convert-to-purchase")]
        public async Task<IActionResult> ConvertToPurchase(int id, CreatePurchaseOrderDto dto)
        {
            try
            {
                var purchase = await _service.ConvertToPurchaseAsync(id, dto);
                return Ok(new { Message = "Purchase order converted to purchase successfully.", Data = purchase });
            }
            catch (System.ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
            catch (System.InvalidOperationException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }
    }
}
