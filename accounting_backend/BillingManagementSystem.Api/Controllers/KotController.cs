using BillingManagementSystem.Application.Dtos.Kot;
using BillingManagementSystem.Application.Dtos.Item;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class KotController : ControllerBase
    {
        private readonly ICategoryService _categoryService;
        private readonly IKotSaleService _kotSaleService;
        private readonly IItemService _itemService;
        private readonly IItemOrderTypePriceService _itemOrderTypePriceService;

        public KotController(
            ICategoryService categoryService,
            IKotSaleService kotSaleService,
            IItemService itemService,
            IItemOrderTypePriceService itemOrderTypePriceService)
        {
            _categoryService = categoryService;
            _kotSaleService = kotSaleService;
            _itemService = itemService;
            _itemOrderTypePriceService = itemOrderTypePriceService;
        }

        /// <summary>
        /// Returns all categories that have KOT items (ItemClass = General/0) with item counts
        /// </summary>
        [HttpGet("categories")]
        public async Task<IActionResult> GetKotCategories([FromQuery] int? branchId = null)
        {
            var result = await _categoryService.GetKotCategorySummariesAsync(branchId);
            return Ok(result);
        }

        /// <summary>
        /// Returns paginated KOT items for a specific category (ItemClass = General/0 only)
        /// </summary>
        [HttpGet("categories/{categoryId}/items")]
        public async Task<IActionResult> GetKotItemsByCategory(int categoryId, [FromQuery] int page = 1, [FromQuery] int pageSize = 30, [FromQuery] string? search = null, [FromQuery] int? branchId = null, [FromQuery] int? orderTypeId = null)
        {
            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 30;
            if (pageSize > 100) pageSize = 100;

            var result = await _categoryService.GetKotItemsByCategoryAsync(categoryId, page, pageSize, search, branchId, orderTypeId);
            return Ok(result);
        }

        /// <summary>
        /// Global search across all categories for KOT items (ItemClass = General/0 only)
        /// </summary>
        [HttpGet("items/search")]
        public async Task<IActionResult> SearchKotItems([FromQuery] string search, [FromQuery] int page = 1, [FromQuery] int pageSize = 30, [FromQuery] int? branchId = null, [FromQuery] int? orderTypeId = null)
        {
            if (string.IsNullOrWhiteSpace(search))
                return BadRequest(new { Message = "Search term is required." });

            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 30;
            if (pageSize > 100) pageSize = 100;

            var result = await _categoryService.SearchKotItemsAsync(search, page, pageSize, branchId, orderTypeId);
            return Ok(result);
        }

        /// <summary>
        /// Returns all KOT items across all categories (ItemClass = General/0 only, paginated)
        /// </summary>
        [HttpGet("items/all")]
        public async Task<IActionResult> GetAllKotItems([FromQuery] int page = 1, [FromQuery] int pageSize = 30, [FromQuery] int? branchId = null, [FromQuery] int? orderTypeId = null)
        {
            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 30;
            if (pageSize > 100) pageSize = 100;

            var result = await _categoryService.GetAllKotItemsAsync(page, pageSize, branchId, orderTypeId);
            return Ok(result);
        }

        /// <summary>
        /// Returns status (Empty/Occupied/OrderDelay/OrderServed) for each table in a branch.
        /// tableCount: total number of tables configured for the branch.
        /// </summary>
        [HttpGet("table-statuses")]
        public async Task<IActionResult> GetTableStatuses([FromQuery] int tableCount, [FromQuery] int? branchId = null)
        {
            if (tableCount < 1) return BadRequest(new { Message = "tableCount must be >= 1." });
            var result = await _kotSaleService.GetTableStatusesAsync(tableCount, branchId);
            return Ok(result);
        }

        /// <summary>
        /// Returns all active KOTs for a specific table with full item details, waiter name, and order type name.
        /// Example: GET /api/Kot/table-kots?branchId=1&tableNo=T1
        /// </summary>
        [HttpGet("table-kots")]
        public async Task<IActionResult> GetKotsByTable([FromQuery] string tableNo, [FromQuery] int? branchId = null)
        {
            if (string.IsNullOrWhiteSpace(tableNo))
                return BadRequest(new { Message = "tableNo is required." });

            var result = await _kotSaleService.GetKotsByTableAsync(tableNo.Trim(), branchId);
            return Ok(result);
        }

        /// <summary>
        /// Mark a KOT as bill generated.
        /// Example: POST /api/Kot/generate-bill
        /// </summary>
        [HttpPost("generate-bill")]
        public async Task<IActionResult> GenerateBill([FromBody] GenerateBillRequestDto dto)
        {
            var result = await _kotSaleService.GenerateBillAsync(dto);
            if (!result.Success)
                return BadRequest(result);
            return Ok(result);
        }

        /// <summary>
        /// Returns all KOTs where GenerateBillStatus is true for a branch.
        /// Example: GET /api/Kot/generated-bills?branchId=123
        /// </summary>
        [HttpGet("generated-bills")]
        public async Task<IActionResult> GetGeneratedBills([FromQuery] int? branchId = null)
        {
            var result = await _kotSaleService.GetGeneratedBillsAsync(branchId);
            return Ok(result);
        }

        /// <summary>
        /// Returns all KOTs where GenerateBillStatus is false (unbilled) for a branch.
        /// Example: GET /api/Kot/unbilled/5
        /// </summary>
        [HttpGet("unbilled/{branchId}")]
        public async Task<IActionResult> GetUnbilledKots(int branchId, [FromQuery] DateTime? fromDate = null, [FromQuery] DateTime? toDate = null)
        {
            var result = await _kotSaleService.GetUnbilledKotsAsync(branchId, fromDate, toDate);
            return Ok(result);
        }

        /// <summary>
        /// Settle KOT bill — cash counter processes payment for one or more KOTs.
        /// Supports removing items (food issues), recalculates totals, processes stock deduction,
        /// journal entries, and payment. Returns full details including billed and removed items.
        /// </summary>
        [HttpPost("settle-bill")]
        public async Task<IActionResult> SettleBill([FromBody] KotSettleBillDto dto)
        {
            var result = await _kotSaleService.SettleBillAsync(dto);
            if (!result.Success)
                return BadRequest(result);
            return Ok(result);
        }

        /// <summary>
        /// Merge 2 or more KOTs into one. The first KOT in the list becomes the primary.
        /// Items from all KOTs are combined under the primary KOT in table-kots response.
        /// Example: POST /api/Kot/merge-kots  { "kotIds": [228, 229] }
        /// </summary>
        [HttpPost("merge-kots")]
        public async Task<IActionResult> MergeKots([FromBody] MergeKotsDto dto)
        {
            var result = await _kotSaleService.MergeKotsAsync(dto);
            if (!result.Success)
                return BadRequest(result);
            return Ok(result);
        }

        /// <summary>
        /// Unmerge a previously merged KOT. Restores all secondary KOTs to individual status.
        /// Example: POST /api/Kot/123/unmerge
        /// </summary>
        [HttpPost("{kotId}/unmerge")]
        public async Task<IActionResult> UnmergeKots(int kotId)
        {
            var result = await _kotSaleService.UnmergeKotsAsync(kotId);
            if (!result.Success)
                return BadRequest(result);
            return Ok(result);
        }

        /// <summary>
        /// Generate KOT — sends order to kitchen. Payment is optional.
        /// </summary>
        [HttpPost("generate-kot")]
        public async Task<IActionResult> GenerateKot([FromBody] GenerateKotDto dto)
        {
            var result = await _kotSaleService.GenerateKotAsync(dto);
            return Ok(result);
        }

        /// <summary>
        /// Quick Bill — creates KOT + processes sale with payment in one shot.
        /// </summary>
        [HttpPost("quick-bill")]
        public async Task<IActionResult> QuickBill([FromBody] KotSaleDto dto)
        {
            var result = await _kotSaleService.QuickBillAsync(dto);
            return Ok(result);
        }

        /// <summary>
        /// Quick Bill Delivery — creates KOT + processes sale with Delivery order type in one shot.
        /// </summary>
        [HttpPost("quick-bill-delivery")]
        public async Task<IActionResult> QuickBillDelivery([FromBody] KotSaleDto dto)
        {
            var result = await _kotSaleService.QuickBillDeliveryAsync(dto);
            return Ok(result);
        }

        /// <summary>
        /// Returns all quick bills (KOTs with Status=Billed and linked to a sale).
        /// Example: GET /api/Kot/quick-bills?branchId=1
        /// </summary>
        [HttpGet("quick-bills")]
        public async Task<IActionResult> GetAllQuickBills([FromQuery] int? branchId = null)
        {
            var result = await _kotSaleService.GetAllQuickBillsAsync(branchId);
            return Ok(result);
        }

        /// <summary>
        /// Returns quick bills filtered to Takeaway order type with Pending takeaway status.
        /// Example: GET /api/Kot/quick-bills-takeaway?branchId=1
        /// </summary>
        [HttpGet("quick-bills-takeaway")]
        public async Task<IActionResult> GetAllQuickBillsTakeaway([FromQuery] int? branchId = null)
        {
            var result = await _kotSaleService.GetAllQuickBillsTakeawayAsync(branchId);
            return Ok(result);
        }

        /// <summary>
        /// Returns a single quick bill takeaway by ID.
        /// Example: GET /api/Kot/quick-bills-takeaway/5
        /// </summary>
        [HttpGet("quick-bills-takeaway/{id:int}")]
        public async Task<IActionResult> GetQuickBillTakeawayById(int id)
        {
            var result = await _kotSaleService.GetQuickBillTakeawayByIdAsync(id);
            if (result == null)
                return NotFound(new { Message = $"Quick bill takeaway with ID {id} not found." });
            return Ok(result);
        }

        /// <summary>
        /// Returns quick bills filtered to Delivery order type with Pending takeaway status.
        /// Example: GET /api/Kot/quick-bills-delivery?branchId=1
        /// </summary>
        [HttpGet("quick-bills-delivery")]
        public async Task<IActionResult> GetAllQuickBillsDelivery([FromQuery] int? branchId = null)
        {
            var result = await _kotSaleService.GetAllQuickBillsDeliveryAsync(branchId);
            return Ok(result);
        }

        /// <summary>
        /// Returns a single quick bill delivery by ID.
        /// Example: GET /api/Kot/quick-bills-delivery/5
        /// </summary>
        [HttpGet("quick-bills-delivery/{id:int}")]
        public async Task<IActionResult> GetQuickBillDeliveryById(int id)
        {
            var result = await _kotSaleService.GetQuickBillDeliveryByIdAsync(id);
            if (result == null)
                return NotFound(new { Message = $"Quick bill delivery with ID {id} not found." });
            return Ok(result);
        }

        /// <summary>
        /// Get KOT details by KOT number (e.g., "KOT1", "KOT25")
        /// </summary>
        [HttpGet("{kotNo:regex(^(?!items$|\\d+$).+)}")]
        public async Task<IActionResult> GetByKotNo(string kotNo)
        {
            var result = await _kotSaleService.GetByKotNoAsync(kotNo);
            if (result == null)
                return NotFound(new { Message = $"KOT '{kotNo}' not found." });
            return Ok(result);
        }

        /// <summary>
        /// Add new items to an existing KOT. Recalculates subtotal, tax, and total.
        /// </summary>
        [HttpPost("{kotId}/add-items")]
        public async Task<IActionResult> AddItemsToKot(int kotId, [FromBody] AddKotItemsDto dto)
        {
            var result = await _kotSaleService.AddItemsToKotAsync(kotId, dto);
            if (!result.Success)
                return BadRequest(new { result.Message });
            return Ok(result);
        }

        /// <summary>
        /// Update a KOT item status (Pending → Served).
        /// When all items in the KOT are Served, the KOT is auto-marked as Completed.
        /// </summary>
        [HttpPatch("items/{kotItemId}/status")]
        public async Task<IActionResult> UpdateKotItemStatus(int kotItemId, [FromBody] UpdateKotItemStatusDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Status))
                return BadRequest(new { Message = "status is required." });

            var result = await _kotSaleService.UpdateKotItemStatusAsync(kotItemId, dto.Status);
            if (!result.Success)
                return BadRequest(new { result.Message });

            return Ok(result);
        }

        /// <summary>
        /// Update a KOT status (Pending → Completed, etc.).
        /// </summary>
        [HttpPatch("{kotId}/status")]
        public async Task<IActionResult> UpdateKotStatus(int kotId, [FromBody] UpdateKotStatusDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Status))
                return BadRequest(new { Message = "status is required." });

            var result = await _kotSaleService.UpdateKotStatusAsync(kotId, dto.Status, dto.KotBatch);
            if (!result.Success)
                return BadRequest(new { result.Message });

            return Ok(result);
        }

        /// <summary>
        /// Update takeaway status (Pending → Completed). Marks all items as Served when completed.
        /// </summary>
        [HttpPatch("{kotId}/takeaway-status")]
        public async Task<IActionResult> UpdateTakeawayStatus(int kotId, [FromBody] UpdateTakeawayStatusDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.TakeawayStatus))
                return BadRequest(new { Message = "takeawayStatus is required." });

            var result = await _kotSaleService.UpdateTakeawayStatusAsync(kotId, dto.TakeawayStatus);
            if (!result.Success)
                return BadRequest(new { result.Message });

            return Ok(result);
        }

        /// <summary>
        /// Update delivery status (Pending → Completed). Marks all items as Served when completed.
        /// </summary>
        [HttpPatch("{kotId}/delivery-status")]
        public async Task<IActionResult> UpdateDeliveryStatus(int kotId, [FromBody] UpdateDeliveryStatusDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.DeliveryStatus))
                return BadRequest(new { Message = "deliveryStatus is required." });

            var result = await _kotSaleService.UpdateDeliveryStatusAsync(kotId, dto.DeliveryStatus);
            if (!result.Success)
                return BadRequest(new { result.Message });

            return Ok(result);
        }

        /// <summary>
        /// Permanently delete a KOT and all its items. Not allowed for billed or sale-linked KOTs.
        /// </summary>
        [HttpDelete("{kotId}")]
        public async Task<IActionResult> DeleteKot(int kotId)
        {
            var result = await _kotSaleService.DeleteKotAsync(kotId);
            if (!result.Success)
                return BadRequest(new { result.Message });
            return Ok(result);
        }

        /// <summary>
        /// Change the table for an active KOT. The KOT must not be Billed, Cancelled, or Paid.
        /// </summary>
        [HttpPatch("{kotId}/change-table")]
        public async Task<IActionResult> ChangeKotTable(int kotId, [FromBody] ChangeKotTableDto dto)
        {
            if (dto.NewTableNo == null || dto.NewTableNo.Count == 0)
                return BadRequest(new { Message = "NewTableNo is required." });

            var result = await _kotSaleService.ChangeTableAsync(kotId, dto);
            if (!result.Success)
                return BadRequest(new { result.Message });

            return Ok(result);
        }

        /// <summary>
        /// Cancel a KOT item partially or fully.
        /// Partial: reduces quantity, recalculates amount and KOT totals.
        /// Full (cancelQuantity >= item quantity): marks item as Cancelled and removes from active list.
        /// </summary>
        [HttpPatch("items/{kotItemId}/cancel")]
        public async Task<IActionResult> CancelKotItem(int kotItemId, [FromBody] CancelKotItemDto dto)
        {
            var result = await _kotSaleService.CancelKotItemAsync(kotItemId, dto);
            if (!result.Success)
                return BadRequest(new { result.Message });

            return Ok(result);
        }

        /// <summary>
        /// Edit prices of one or more KOT items in a single request. All items must belong to the same KOT.
        /// </summary>
        [HttpPatch("items/edit-price")]
        public async Task<IActionResult> EditKotItemPrice([FromBody] EditKotItemPriceDto dto)
        {
            var result = await _kotSaleService.EditKotItemPriceAsync(dto);
            if (!result.Success)
                return BadRequest(new { result.Message });

            return Ok(result);
        }

        /// <summary>
        /// Create a new KOT item (ItemClass is forced to General/0)
        /// </summary>
        [HttpPost("items")]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> CreateKotItem([FromForm] CreateItemDto dto)
        {
            try
            {

                // Parse JSON variant strings from form data (when sent as -F 'Variants={...}')
                var variantStrings = Request.Form["Variants"].ToList();
                if (variantStrings.Any() && (dto.Variants == null || !dto.Variants.Any()))
                {
                    dto.Variants = new List<VariantInputDto>();
                    foreach (var variantJson in variantStrings)
                    {
                        if (!string.IsNullOrWhiteSpace(variantJson))
                        {
                            try
                            {
                                var variant = System.Text.Json.JsonSerializer.Deserialize<VariantInputDto>(variantJson,
                                    new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                                if (variant != null)
                                {
                                    dto.Variants.Add(variant);
                                }
                            }
                            catch (System.Text.Json.JsonException)
                            {
                                // Skip invalid JSON
                            }
                        }
                    }
                }

                var created = await _itemService.CreateAsync(dto);
                return CreatedAtAction(nameof(GetAllKotItems), new { id = created.Id }, created);
            }
            catch (InvalidOperationException ex)
            {
                return Conflict(new { error = ex.Message });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// Bulk create or update item prices for a specific order type.
        /// Each item can have a different SalesRate, MRP, Tax per order type.
        /// </summary>
        [HttpPost("item-prices/bulk-update")]
        public async Task<IActionResult> BulkUpdateItemOrderTypePrices([FromBody] BulkUpdateItemOrderTypePriceDto dto)
        {
            var result = await _itemOrderTypePriceService.BulkUpdatePricesAsync(dto);
            if (!result.Success)
                return BadRequest(result);
            return Ok(result);
        }

        /// <summary>
        /// Bulk update SalesRate of ALL items for a specific order type using a percentage adjustment.
        /// E.g., +10% increases all prices by 10%, -5% decreases by 5%, 0 copies base price as-is.
        /// </summary>
        [HttpPost("item-prices/bulk-update-all")]
        public async Task<IActionResult> BulkUpdateAllItemsPrices([FromBody] BulkUpdateAllItemsPriceDto dto)
        {
            var result = await _itemOrderTypePriceService.BulkUpdateAllItemsPriceAsync(dto);
            if (!result.Success)
                return BadRequest(result);
            return Ok(result);
        }

        /// <summary>
        /// Get all item price overrides for a specific order type.
        /// Returns prices with original item prices for comparison.
        /// </summary>
        [HttpGet("item-prices/by-order-type/{orderTypeId}")]
        public async Task<IActionResult> GetItemPricesByOrderType(int orderTypeId, [FromQuery] int? branchId = null)
        {
            var result = await _itemOrderTypePriceService.GetPricesByOrderTypeAsync(orderTypeId, branchId);
            return Ok(result);
        }

        /// <summary>
        /// Get the price override for a specific item and order type.
        /// </summary>
        [HttpGet("item-prices/{itemId}/order-type/{orderTypeId}")]
        public async Task<IActionResult> GetItemOrderTypePrice(int itemId, int orderTypeId, [FromQuery] int? branchId = null)
        {
            var result = await _itemOrderTypePriceService.GetPriceAsync(itemId, orderTypeId, branchId);
            if (result == null)
                return NotFound(new { Message = "Price override not found for this item and order type." });
            return Ok(result);
        }

        /// <summary>
        /// Delete a specific item order type price override by ID.
        /// </summary>
        [HttpDelete("item-prices/{id}")]
        public async Task<IActionResult> DeleteItemOrderTypePrice(int id)
        {
            var deleted = await _itemOrderTypePriceService.DeletePriceAsync(id);
            if (!deleted)
                return NotFound(new { Message = "Price override not found." });
            return NoContent();
        }

        /// <summary>
        /// Delete all item price overrides for a specific order type.
        /// </summary>
        [HttpDelete("item-prices/by-order-type/{orderTypeId}")]
        public async Task<IActionResult> DeleteItemPricesByOrderType(int orderTypeId, [FromQuery] int? branchId = null)
        {
            var deleted = await _itemOrderTypePriceService.DeletePricesByOrderTypeAsync(orderTypeId, branchId);
            if (!deleted)
                return NotFound(new { Message = "No price overrides found for this order type." });
            return NoContent();
        }

        /// <summary>
        /// Update an existing KOT item (ItemClass is forced to General/0)
        /// </summary>
        [HttpPut("items/{id}")]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> UpdateKotItem(int id, [FromForm] UpdateItemDto dto)
        {
            try
            {

                // Parse JSON variant strings from form data (when sent as -F 'Variants={...}')
                var variantStrings = Request.Form["Variants"].ToList();
                if (variantStrings.Any() && (dto.Variants == null || !dto.Variants.Any()))
                {
                    dto.Variants = new List<VariantInputDto>();
                    foreach (var variantJson in variantStrings)
                    {
                        if (!string.IsNullOrWhiteSpace(variantJson))
                        {
                            try
                            {
                                var variant = System.Text.Json.JsonSerializer.Deserialize<VariantInputDto>(variantJson,
                                    new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                                if (variant != null)
                                {
                                    dto.Variants.Add(variant);
                                }
                            }
                            catch (System.Text.Json.JsonException)
                            {
                                // Skip invalid JSON
                            }
                        }
                    }
                }

                var updated = await _itemService.UpdateAsync(id, dto);
                if (!updated) return NotFound();
                return NoContent();
            }
            catch (InvalidOperationException ex)
            {
                return Conflict(new { error = ex.Message });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }
    }
}
