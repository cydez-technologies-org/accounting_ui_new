using BillingManagementSystem.Application.Dtos.Common;
using BillingManagementSystem.Application.Dtos.Item;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class ItemsController(IItemService service, IBranchService branchService, ApplicationDbContext db) : ControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<PaginatedResult<ItemDto>>> GetAll(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            [FromQuery] string? search = null,
            [FromQuery] int? branchId = null,
            [FromQuery] int? categoryId = null,
            [FromQuery] int? itemClass = null)
        {
            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 20;
            if (pageSize > 100) pageSize = 100;
            var result = await service.GetAllPagedAsync(page, pageSize, search, branchId, categoryId, itemClass);
            return Ok(result);
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<ItemDto>> GetById(int id)
        {
            var item = await service.GetByIdAsync(id);
            if (item == null) return NotFound();
            return Ok(item);
        }

        [HttpGet("by-category/{categoryId}")]
        public async Task<ActionResult<IEnumerable<ItemDto>>> GetByCategory(int categoryId)
            => Ok(await service.GetByCategoryIdAsync(categoryId));

        [HttpGet("by-branch/{branchId}")]
        public async Task<ActionResult<IEnumerable<ItemDto>>> GetByBranch(int branchId)
            => Ok(await service.GetByBranchIdAsync(branchId));

        [HttpGet("create-form-data")]
        public async Task<ActionResult> GetCreateFormData()
        {
            try
            {
                var userId = User.FindFirst("UserId")?.Value;
                var branchIdClaim = User.FindFirst("BranchId")?.Value;
                
                if (string.IsNullOrEmpty(userId))
                    return Unauthorized(new { message = "User ID not found in token" });

                IEnumerable<dynamic> branches;
                
                if (string.IsNullOrEmpty(branchIdClaim) || branchIdClaim == "null")
                {
                    branches = await branchService.GetByAdminIdAsync(userId);
                }
                else
                {
                    var branch = await branchService.GetByIdAsync(int.Parse(branchIdClaim));
                    branches = branch != null ? new[] { branch } : new List<dynamic>();
                }

                return Ok(new { branches });
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        [HttpPost]
        [Consumes("multipart/form-data")]
        public async Task<ActionResult> Create([FromForm] CreateItemDto dto)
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

                var created = await service.CreateAsync(dto);
                return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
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

        [HttpPut("{id}")]
        [Consumes("multipart/form-data")]
        public async Task<ActionResult> Update(int id, [FromForm] UpdateItemDto dto)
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

                var updated = await service.UpdateAsync(id, dto);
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

        [HttpDelete("{id}")]
        public async Task<ActionResult> Delete(int id)
        {
            try
            {
                var deleted = await service.DeleteAsync(id);
                if (!deleted) return NotFound();
                return NoContent();
            }
            catch (Microsoft.EntityFrameworkCore.DbUpdateException)
            {
                return Conflict(new { message = "This item cannot be deleted because it is used in existing transactions." });
            }
        }

        [HttpGet("{itemId}/stock-movement-history")]
        public async Task<ActionResult> GetStockMovementHistory(int itemId, [FromQuery] DateTime? fromDate, [FromQuery] DateTime? toDate)
        {
            try
            {
                var history = await service.GetStockMovementHistoryAsync(itemId, fromDate, toDate);
                if (history == null) 
                    return NotFound(new { message = "Item not found" });
                return Ok(history);
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        // ============================================
        // VARIANT ENDPOINTS
        // ============================================

        /// <summary>
        /// Get item with variants
        /// </summary>
        [HttpGet("{id}/with-variants")]
        public async Task<ActionResult<ItemDto>> GetByIdWithVariants(int id)
        {
            var item = await service.GetByIdWithVariantsAsync(id);
            if (item == null) return NotFound();
            return Ok(item);
        }

        /// <summary>
        /// Get all variants for an item
        /// </summary>
        [HttpGet("{itemId}/variants")]
        public async Task<ActionResult<IEnumerable<ItemVariantDto>>> GetVariants(int itemId)
        {
            try
            {
                var variants = await service.GetVariantsAsync(itemId);
                return Ok(variants);
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// Add a variant to an item
        /// </summary>
        [HttpPost("{itemId}/variants")]
        public async Task<ActionResult<ItemVariantDto>> AddVariant(int itemId, [FromBody] CreateItemVariantDto dto)
        {
            try
            {
                dto.ItemId = itemId;
                var variant = await service.AddVariantAsync(dto);
                return CreatedAtAction(nameof(GetVariants), new { itemId }, variant);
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
        /// Update a variant
        /// </summary>
        [HttpPut("variants/{variantId}")]
        public async Task<ActionResult> UpdateVariant(int variantId, [FromBody] UpdateItemVariantDto dto)
        {
            try
            {
                var updated = await service.UpdateVariantAsync(variantId, dto);
                if (!updated) return NotFound();
                return NoContent();
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        /// <summary>
        /// Delete a variant
        /// </summary>
        [HttpDelete("variants/{variantId}")]
        public async Task<ActionResult> DeleteVariant(int variantId)
        {
            var deleted = await service.DeleteVariantAsync(variantId);
            if (!deleted) return NotFound();
            return NoContent();
        }

        /// <summary>
        /// Bulk import items from an Excel file.
        /// Accepts .xlsx file + comma-separated branchIds.
        /// Auto-creates missing categories and manufacturers.
        /// Skips duplicates by ItemCode, ItemName, or Barcode.
        /// </summary>
        [HttpPost("bulk-import")]
        [Consumes("multipart/form-data")]
        public async Task<ActionResult<BulkImportResultDto>> BulkImport(
            IFormFile file,
            [FromForm] string branchIds)
        {
            if (file == null || file.Length == 0)
                return BadRequest(new { error = "Excel file is required" });

            if (string.IsNullOrWhiteSpace(branchIds))
                return BadRequest(new { error = "At least one branchId is required" });

            var branchIdList = branchIds.Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(id => int.TryParse(id.Trim(), out var parsed) ? parsed : 0)
                .Where(id => id > 0)
                .ToList();

            if (branchIdList.Count == 0)
                return BadRequest(new { error = "Invalid branchIds format. Use comma-separated integers (e.g., '13,14')" });

            try
            {
                using var ms = new MemoryStream();
                await file.CopyToAsync(ms);

                var result = await service.BulkImportAsync(ms.ToArray(), branchIdList);
                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { error = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = "Bulk import failed", details = ex.Message });
            }
        }

        /// <summary>
        /// Export items from one or more branches as an Excel file (header-based, compatible with bulk-import-mapped).
        /// </summary>
        [HttpPost("bulk-export")]
        [Consumes("multipart/form-data")]
        [Produces("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
        public async Task<IActionResult> BulkExport([FromForm] string branchIds, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(branchIds))
                return BadRequest(new { error = "At least one branchId is required" });

            var branchIdList = branchIds.Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(id => int.TryParse(id.Trim(), out var parsed) ? parsed : 0)
                .Where(id => id > 0)
                .Distinct()
                .ToList();

            if (branchIdList.Count == 0)
                return BadRequest(new { error = "Invalid branchIds format. Use comma-separated integers (e.g., '13,14')" });

            try
            {
                var fileBytes = await service.ExportItemsAsync(branchIdList, cancellationToken);
                return File(
                    fileBytes,
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    "items_export.xlsx");
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { error = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = "Item export failed", details = ex.Message });
            }
        }

        /// <summary>
        /// Get import history (how many items imported and when)
        /// </summary>
        [HttpGet("import-history")]
        public async Task<ActionResult<List<ImportHistoryDto>>> GetImportHistory()
        {
            var history = await service.GetImportHistoryAsync();
            return Ok(history);
        }

        /// <summary>
        /// Delete the items created by an import (undo import).
        /// Items already used in sales/purchases/KOT/etc. are kept and listed in the response.
        /// </summary>
        [HttpDelete("import-history/{id:int}")]
        public async Task<ActionResult<DeleteImportResultDto>> DeleteImport(int id)
        {
            try
            {
                var result = await service.DeleteImportAsync(id);
                if (result == null) return NotFound(new { message = "Import history not found" });
                return Ok(result);
            }
            catch (InvalidOperationException ex)
            {
                return Conflict(new { message = ex.Message });
            }
        }

        /// <summary>
        /// Bulk import items from JSON payload.
        /// Flutter app parses Excel by header name and sends structured data.
        /// </summary>
        [HttpPost("bulk-import-mapped")]
        public async Task<ActionResult<BulkImportResultDto>> BulkImportMapped(
            [FromBody] BulkImportMappedDto dto)
        {
            if (dto.Items == null || dto.Items.Count == 0)
                return BadRequest(new { error = "Items list is required and cannot be empty" });

            if (dto.BranchIds == null || dto.BranchIds.Count == 0)
                return BadRequest(new { error = "At least one branchId is required" });

            try
            {
                var result = await service.BulkImportMappedAsync(dto);
                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { error = ex.Message });
            }
            catch (Exception ex)
            {
                var innerMsg = ex.InnerException?.Message ?? ex.Message;
                return StatusCode(500, new { error = "Bulk import failed", details = innerMsg });
            }
        }

        /// <summary>
        /// Bulk adjust stock quantities — Set (physical count), Increase, or Decrease.
        /// itemId + variantId=null  → base item / Qty variant stock.
        /// variantId + itemId=null  → Feature variant stock.
        /// </summary>
        [HttpPost("adjust-stock")]
        public async Task<IActionResult> AdjustStock([FromBody] BulkAdjustStockDto dto)
        {
            if (dto.Items == null || dto.Items.Count == 0)
                return BadRequest(new { success = false, message = "No items provided." });

            var results = await service.BulkAdjustStockAsync(dto);

            var updatedCount = results.Count(r => r.Success);
            var failedCount  = results.Count(r => !r.Success);

            var message = failedCount == 0
                ? $"{updatedCount} item stock{(updatedCount == 1 ? "" : "s")} adjusted successfully."
                : $"{updatedCount} adjusted successfully, {failedCount} failed.";

            return Ok(new { success = failedCount == 0 || updatedCount > 0, message, results });
        }

        [HttpGet("adjust-stock-History")]
        public async Task<IActionResult> GetAdjustStockHistory(
            [FromQuery] int? branchId,
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate)
        {
            var storeId = int.TryParse(User.FindFirst("StoreId")?.Value, out var sid) ? sid : (int?)null;

            var query = db.StockAdjustments
                .Include(s => s.Item)
                .Include(s => s.Variant)
                .Where(s => (storeId == null || s.StoreId == storeId));

            if (branchId.HasValue)
                query = query.Where(s => s.BranchId == branchId);
            if (fromDate.HasValue)
                query = query.Where(s => s.AdjustmentDate >= fromDate.Value.Date);
            if (toDate.HasValue)
                query = query.Where(s => s.AdjustmentDate < toDate.Value.Date.AddDays(1));

            var results = await query
                .OrderByDescending(s => s.AdjustmentDate)
                .Select(s => new
                {
                    s.Id,
                    StockAdjustmentCode = s.StockAdjustmentCode ?? "",
                    ItemName = s.Variant != null
                        ? (s.Item != null ? s.Item.ItemName + " - " + s.Variant.Name : s.Variant.Name)
                        : (s.Item != null ? s.Item.ItemName : "Unknown"),
                    ItemCode = s.Item != null ? s.Item.ItemCode : null,
                    CurrentStock = s.NewStock,
                    AdjustmentStock = s.PreviousStock,
                    ChangeStock = s.Difference,
                    Operation = s.Difference >= 0 ? "Increment" : "Decrement",
                    Reason = s.Reason,
                    AdjustmentDate = s.AdjustmentDate
                })
                .AsNoTracking()
                .ToListAsync();

            return Ok(new { success = true, data = results });
        }

        // ============================================
        // ADDITIONAL BARCODE ENDPOINTS
        // ============================================

        [HttpGet("{itemId}/additional-barcodes")]
        public async Task<ActionResult<List<AdditionalBarcodeDto>>> GetAdditionalBarcodes(int itemId)
            => Ok(await service.GetAdditionalBarcodesAsync(itemId));

        [HttpPost("{itemId}/additional-barcodes")]
        public async Task<ActionResult<AdditionalBarcodeDto>> AddAdditionalBarcode(int itemId, [FromBody] CreateAdditionalBarcodeDto dto)
        {
            try
            {
                var result = await service.AddAdditionalBarcodeAsync(itemId, dto);
                return CreatedAtAction(nameof(GetAdditionalBarcodes), new { itemId }, result);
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

        [HttpPut("additional-barcodes/{id}")]
        public async Task<ActionResult> UpdateAdditionalBarcode(int id, [FromBody] UpdateAdditionalBarcodeDto dto)
        {
            try
            {
                var updated = await service.UpdateAdditionalBarcodeAsync(id, dto);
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

        [HttpDelete("additional-barcodes/{id}")]
        public async Task<ActionResult> DeleteAdditionalBarcode(int id)
        {
            var deleted = await service.DeleteAdditionalBarcodeAsync(id);
            if (!deleted) return NotFound();
            return NoContent();
        }
    }
}
