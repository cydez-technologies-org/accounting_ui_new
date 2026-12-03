using BillingManagementSystem.Application.Dtos.Item;
using BillingManagementSystem.Application.Dtos.Pos;
using BillingManagementSystem.Application.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class PosController : ControllerBase
    {
        private readonly IPosService _service;
        private readonly ICategoryService _categoryService;
        private readonly ICustomerService _customerService;
        private readonly IPermissionService _permissionService;
        private readonly IItemService _itemService;
        private readonly IRentalSaleService _rentalSaleService;
        private readonly ILaundryOrderService _laundryOrderService;

        public PosController(IPosService service, ICategoryService categoryService, ICustomerService customerService, IPermissionService permissionService, IItemService itemService, IRentalSaleService rentalSaleService, ILaundryOrderService laundryOrderService)
        {
            _service = service;
            _categoryService = categoryService;
            _customerService = customerService;
            _permissionService = permissionService;
            _itemService = itemService;
            _rentalSaleService = rentalSaleService;
            _laundryOrderService = laundryOrderService;
        }

        [HttpGet("sale/{**billNo}")]
        public async Task<IActionResult> GetSaleByBillNo(string billNo)
        {
            var result = await _service.GetSaleByBillNoAsync(billNo);
            if (result == null) return NotFound();
            return Ok(result);
        }

        /// <summary>
        /// Track a serial number across purchase and sale records.
        /// Returns purchase entry and sale/local sale details for the given serial number.
        /// </summary>
        [HttpGet("serial-tracking/{serialNumber}")]
        public async Task<IActionResult> TrackSerialNumber(string serialNumber, [FromQuery] int? branchId = null)
        {
            var result = await _service.TrackSerialNumberAsync(serialNumber, branchId);
            return Ok(result);
        }

        [HttpGet("ItemsWithCategory")]
        public async Task<IActionResult> GetItemsWithCategory()
        {
            var result = await _categoryService.GetAllAsync();
            return Ok(result);
        }

        /// <summary>
        /// Returns all categories without items (lightweight for POS category tabs)
        /// </summary>
        [HttpGet("categories")]
        public async Task<IActionResult> GetCategories([FromQuery] int? branchId = null, [FromQuery] string? type = null, [FromQuery] string? priceListName = null)
        {
            var result = await _categoryService.GetCategorySummariesAsync(branchId, type);
            return Ok(result);
        }

        /// <summary>
        /// Returns paginated items for a specific category with optional search
        /// </summary>
        [HttpGet("categories/{categoryId}/items")]
        public async Task<IActionResult> GetItemsByCategory(int categoryId, [FromQuery] int page = 1, [FromQuery] int pageSize = 30, [FromQuery] string? search = null, [FromQuery] int? branchId = null, [FromQuery] string? type = null, [FromQuery] string? priceListName = null)
        {
            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 30;
            if (pageSize > 100) pageSize = 100;

            var result = await _categoryService.GetItemsByCategoryAsync(categoryId, page, pageSize, search, branchId, type, priceListName);
            return Ok(result);
        }

        /// <summary>
        /// Global search across all categories — searches by item name, barcode, item code, regional name, or variant barcode
        /// </summary>
        [HttpGet("items/search")]
        public async Task<IActionResult> SearchItems([FromQuery] string search, [FromQuery] int page = 1, [FromQuery] int pageSize = 30, [FromQuery] int? branchId = null, [FromQuery] string? type = null, [FromQuery] string? priceListName = null)
        {
            if (string.IsNullOrWhiteSpace(search))
                return BadRequest(new { Message = "Search term is required." });

            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 30;
            if (pageSize > 100) pageSize = 100;

            var result = await _categoryService.SearchItemsAsync(search, page, pageSize, branchId, type, priceListName);
            return Ok(result);
        }

        /// <summary>
        /// Returns all items across all categories (paginated) — for "All" tab in POS
        /// </summary>
        [HttpGet("items/all")]
        public async Task<IActionResult> GetAllItems([FromQuery] int page = 1, [FromQuery] int pageSize = 30, [FromQuery] int? branchId = null)
        {
            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 30;
            if (pageSize > 100) pageSize = 100;

            var result = await _categoryService.GetAllItemsAsync(page, pageSize, branchId);
            return Ok(result);
        }

        [HttpGet("items/barcode/{barcode}")]
        public async Task<IActionResult> GetItemByBarcode(string barcode)
        {
            var result = await _service.GetItemByBarcodeAsync(barcode);
            if (result == null) return NotFound();
            return Ok(result);
        }

        [HttpPost("items/barcode/auto-setup")]
        public async Task<IActionResult> AutoSetupBranchBarcodes([FromQuery] int branchId)
        {
            if (branchId <= 0)
                return BadRequest(new { Success = false, Message = "Valid branchId is required." });

            try
            {
                var result = await _itemService.AutoSetupBranchBarcodesAsync(branchId);
                return Ok(new { Success = true, Message = "Barcode auto setup completed.", Data = result });
            }
            catch (ArgumentException ex)
            {
                return NotFound(new { Success = false, Message = ex.Message });
            }
        }

        [HttpGet("customers")]
        public async Task<IActionResult> GetCustomers()
        {
            var result = await _customerService.GetAllAsync();
            return Ok(result);
        }

        [HttpPost("sale")]
        public async Task<IActionResult> ProcessSale([FromBody] SaleDto sale)
        {
            var result = await _service.ProcessSaleAsync(sale);
            return Ok(result);
        }

        [HttpPut("sale/{id}")]
        public async Task<IActionResult> UpdateSale(int id, [FromBody] SaleDto sale)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
                return Unauthorized(new { Success = false, Message = "User not authenticated." });

            var hasPermission = await _permissionService.HasPermissionAsync(userId, "UPDATE_INVOICE");
            if (!hasPermission)
                return StatusCode(403, new PosSaleResultDto { Success = false, Message = "You do not have permission to update invoices." });

            var result = await _service.UpdateSaleAsync(id, sale);
            if (!result.Success)
                return BadRequest(result);
            return Ok(result);
        }

        [HttpDelete("sale/{id}")]
        public async Task<IActionResult> DeleteSale(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
                return Unauthorized(new { Success = false, Message = "User not authenticated." });

            var hasPermission = await _permissionService.HasPermissionAsync(userId, "DELETE_INVOICE");
            if (!hasPermission)
                return StatusCode(403, new PosSaleResultDto { Success = false, Message = "You do not have permission to delete invoices." });

            var result = await _service.DeleteSaleAsync(id);
            if (!result.Success)
                return BadRequest(result);
            return Ok(result);
        }

        #region Held Cart Endpoints

        /// <summary>
        /// Hold/park the current cart for later
        /// </summary>
        [HttpPost("hold")]
        public async Task<IActionResult> HoldCart([FromBody] HoldCartDto dto)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
                return Unauthorized(new { Success = false, Message = "User not authenticated." });

            var result = await _service.HoldCartAsync(dto, userId);
            if (!result.Success)
                return BadRequest(result);
            return Ok(result);
        }

        /// <summary>
        /// Get all held carts for the current branch
        /// </summary>
        [HttpGet("held")]
        public async Task<IActionResult> GetHeldCarts([FromQuery] int? branchId = null, [FromQuery] DateTime? fromDate = null, [FromQuery] DateTime? toDate = null)
        {
            var result = await _service.GetHeldCartsAsync(branchId, fromDate, toDate);
            return Ok(result);
        }

        /// <summary>
        /// Get a specific held cart with full item details
        /// </summary>
        [HttpGet("held/{id}")]
        public async Task<IActionResult> GetHeldCart(int id)
        {
            var result = await _service.GetHeldCartByIdAsync(id);
            if (result == null)
                return NotFound(new { Success = false, Message = "Held cart not found." });
            return Ok(result);
        }

        /// <summary>
        /// Update items in an existing held cart
        /// </summary>
        [HttpPut("held/{id}")]
        public async Task<IActionResult> UpdateHeldCart(int id, [FromBody] HoldCartDto dto)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
                return Unauthorized(new { Success = false, Message = "User not authenticated." });

            var result = await _service.UpdateHeldCartAsync(id, dto, userId);
            if (!result.Success)
                return BadRequest(result);
            return Ok(result);
        }

        /// <summary>
        /// Restore a held cart (returns items and deletes the held cart)
        /// </summary>
        [HttpPost("held/{id}/restore")]
        public async Task<IActionResult> RestoreHeldCart(int id)
        {
            var result = await _service.RestoreHeldCartAsync(id);
            if (!result.Success)
                return BadRequest(result);
            return Ok(result);
        }

        /// <summary>
        /// Delete a held cart without restoring
        /// </summary>
        [HttpDelete("held/{id}")]
        public async Task<IActionResult> DeleteHeldCart(int id)
        {
            var result = await _service.DeleteHeldCartAsync(id);
            if (!result.Success)
                return BadRequest(result);
            return Ok(result);
        }

        #endregion

        /// <summary>
        /// Bulk update sale rates for multiple items and their variants
        /// </summary>
        [HttpPost("items/update-laundry-rate")]
        public async Task<IActionResult> UpdateItemLaundryRate([FromBody] BulkUpdateLaundryRateDto dto)
        {
            if (dto.Items == null || dto.Items.Count == 0)
                return BadRequest(new { Success = false, Message = "No items provided." });

            var results = await _itemService.BulkUpdateLaundryRatesAsync(dto);

            var updatedCount = results.Count(r => r.Success);
            var failedCount  = results.Count(r => !r.Success);

            if (failedCount > 0 && updatedCount == 0)
                return BadRequest(new { Success = false, Message = $"{failedCount} item(s) could not be updated." });

            var message = failedCount == 0
                ? $"{updatedCount} item laundry rate{(updatedCount == 1 ? "" : "s")} updated successfully."
                : $"{updatedCount} item laundry rate{(updatedCount == 1 ? "" : "s")} updated successfully, {failedCount} failed.";

            return Ok(new { Success = true, Message = message });
        }

        [HttpPost("items/update-sale-rate")]
        public async Task<IActionResult> UpdateItemSaleRate([FromBody] BulkUpdateSaleRateDto dto)
        {
            if (dto.Items == null || dto.Items.Count == 0)
                return BadRequest(new { Success = false, Message = "No items provided." });

            var results = await _itemService.BulkUpdateSaleRatesAsync(dto);

            var updatedCount = results.Count(r => r.Success);
            var failedCount  = results.Count(r => !r.Success);

            if (failedCount > 0 && updatedCount == 0)
                return BadRequest(new { Success = false, Message = $"{failedCount} item(s) could not be updated." });

            var message = failedCount == 0
                ? $"{updatedCount} item sale rate{(updatedCount == 1 ? "" : "s")} updated successfully."
                : $"{updatedCount} item sale rate{(updatedCount == 1 ? "" : "s")} updated successfully, {failedCount} failed.";

            return Ok(new { Success = true, Message = message });
        }

        #region Rental Sale Endpoints

        /// <summary>
        /// Create a new rental sale (status: pending, no invoice generated)
        /// </summary>
        [HttpPost("rentalsale")]
        public async Task<IActionResult> CreateRentalSale([FromBody] RentalSaleDto dto)
        {
            var result = await _rentalSaleService.CreateRentalSaleAsync(dto);
            if (!result.Success)
                return BadRequest(result);
            return Ok(result);
        }

        /// <summary>
        /// Get rental sales filtered by branch, from date, and to date
        /// </summary>
        [HttpGet("rentalsale")]
        public async Task<IActionResult> GetRentalSales([FromQuery] int? branchId = null, [FromQuery] DateTime? fromDate = null, [FromQuery] DateTime? toDate = null)
        {
            var result = await _rentalSaleService.GetRentalSalesAsync(branchId, fromDate, toDate);
            return Ok(result);
        }

        /// <summary>
        /// Get pending rental sales filtered by branch (paginated)
        /// </summary>
        [HttpGet("rentalsale-pending")]
        public async Task<IActionResult> GetRentalSalesPending([FromQuery] int? branchId = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        {
            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 20;
            if (pageSize > 100) pageSize = 100;
            var result = await _rentalSaleService.GetRentalSalesPendingAsync(branchId, page, pageSize);
            return Ok(result);
        }

        /// <summary>
        /// Get completed rental sales filtered by branch (paginated)
        /// </summary>
        [HttpGet("rentalsale-completed")]
        public async Task<IActionResult> GetRentalSalesCompleted([FromQuery] int? branchId = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        {
            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 20;
            if (pageSize > 100) pageSize = 100;
            var result = await _rentalSaleService.GetRentalSalesCompletedAsync(branchId, page, pageSize);
            return Ok(result);
        }

        /// <summary>
        /// Get rental sale invoices (only completed with invoice generated)
        /// </summary>
        [HttpGet("rentalsaleinvoice")]
        public async Task<IActionResult> GetRentalSaleInvoices([FromQuery] int? branchId = null, [FromQuery] DateTime? fromDate = null, [FromQuery] DateTime? toDate = null)
        {
            var result = await _rentalSaleService.GetRentalSaleInvoicesAsync(branchId, fromDate, toDate);
            return Ok(result);
        }

        /// <summary>
        /// Get a single rental sale by reference number with full details
        /// </summary>
        [HttpGet("rentalsale/{referenceNo}")]
        public async Task<IActionResult> GetRentalSaleByReferenceNo(string referenceNo, [FromQuery] int? branchId = null)
        {
            var result = await _rentalSaleService.GetRentalSaleByReferenceNoAsync(referenceNo, branchId);
            if (result == null)
                return NotFound(new { Success = false, Message = "Rental sale not found." });
            return Ok(result);
        }

        /// <summary>
        /// Update a rental sale (complete it with return date and payment details)
        /// </summary>
        [HttpPut("rentalsale/{id}")]
        public async Task<IActionResult> UpdateRentalSale(int id, [FromBody] RentalSaleDto dto)
        {
            var result = await _rentalSaleService.UpdateRentalSaleAsync(id, dto);
            if (!result.Success)
                return BadRequest(result);
            return Ok(result);
        }

        /// <summary>
        /// Create a new laundry order
        /// </summary>
        [HttpPost("laundryorder")]
        public async Task<IActionResult> CreateLaundryOrder([FromBody] LaundryOrderDto dto)
        {
            var result = await _laundryOrderService.CreateLaundryOrderAsync(dto);
            if (!result.Success)
                return BadRequest(result);
            return Ok(result);
        }

        /// <summary>
        /// Get laundry orders filtered by branch and date range
        /// </summary>
        [HttpGet("laundryorder")]
        public async Task<IActionResult> GetLaundryOrders([FromQuery] int? branchId = null, [FromQuery] DateTime? fromDate = null, [FromQuery] DateTime? toDate = null)
        {
            var result = await _laundryOrderService.GetLaundryOrdersAsync(branchId, fromDate, toDate);
            return Ok(result);
        }

        /// <summary>
        /// Get a laundry order by id with full details
        /// </summary>
        [HttpGet("laundryorder/{id}")]
        public async Task<IActionResult> GetLaundryOrderById(int id, [FromQuery] int? branchId = null)
        {
            var result = await _laundryOrderService.GetLaundryOrderByIdAsync(id, branchId);
            if (result == null)
                return NotFound(new { Success = false, Message = "Laundry order not found." });
            return Ok(result);
        }

        /// <summary>
        /// Update a laundry order
        /// </summary>
        [HttpPut("laundryorder/{id}")]
        public async Task<IActionResult> UpdateLaundryOrder(int id, [FromBody] LaundryOrderDto dto)
        {
            var result = await _laundryOrderService.UpdateLaundryOrderAsync(id, dto);
            if (!result.Success)
                return BadRequest(result);
            return Ok(result);
        }

        /// <summary>
        /// Delete a laundry order
        /// </summary>
        [HttpDelete("laundryorder/{id}")]
        public async Task<IActionResult> DeleteLaundryOrder(int id)
        {
            var result = await _laundryOrderService.DeleteLaundryOrderAsync(id);
            if (!result.Success)
                return BadRequest(result);
            return Ok(result);
        }

        /// <summary>
        /// Update laundry order status
        /// </summary>
        [HttpPatch("laundryorder/{id}/status")]
        public async Task<IActionResult> UpdateLaundryOrderStatus(int id, [FromBody] LaundryStatusUpdateDto dto)
        {
            var result = await _laundryOrderService.UpdateStatusAsync(id, dto.Status);
            if (!result.Success)
                return BadRequest(result);
            return Ok(result);
        }
        /// <summary>
        /// Get pending laundry orders
        /// </summary>
        [HttpGet("laundryorderstatus-pending")]
        public async Task<IActionResult> GetLaundryOrdersPending([FromQuery] int? branchId = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        {
            var statuses = new[] { "collected", "sorting", "soaking", "washing", "drycleaning", "rinsing", "drying", "ironing", "steampressing", "folding" };
            var result = await _laundryOrderService.GetLaundryOrdersByStatusAsync(branchId, statuses, page, pageSize);
            return Ok(result);
        }

        /// <summary>
        /// Get completed laundry orders
        /// </summary>
        [HttpGet("laundryorderstatus-completed")]
        public async Task<IActionResult> GetLaundryOrdersCompleted([FromQuery] int? branchId = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        {
            var result = await _laundryOrderService.GetLaundryOrdersByStatusAsync(branchId, new[] { "completed" }, page, pageSize);
            return Ok(result);
        }

        /// <summary>
        /// Get delivered laundry orders
        /// </summary>
        [HttpGet("laundryorderstatus-delivered")]
        public async Task<IActionResult> GetLaundryOrdersDelivered([FromQuery] int? branchId = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        {
            var result = await _laundryOrderService.GetLaundryOrdersByStatusAsync(branchId, new[] { "delivered" }, page, pageSize);
            return Ok(result);
        }

        /// <summary>
        /// Get cancelled laundry orders
        /// </summary>
        [HttpGet("laundryorderstatus-cancelled")]
        public async Task<IActionResult> GetLaundryOrdersCancelled([FromQuery] int? branchId = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        {
            var result = await _laundryOrderService.GetLaundryOrdersByStatusAsync(branchId, new[] { "cancelled" }, page, pageSize);
            return Ok(result);
        }

        #endregion
    }
}