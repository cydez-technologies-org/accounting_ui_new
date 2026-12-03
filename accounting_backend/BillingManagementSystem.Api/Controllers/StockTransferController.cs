using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using BillingManagementSystem.Infrastructure;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Domain.Helpers;
using BillingManagementSystem.Infrastructure.Extensions;
using BillingManagementSystem.Application.Dtos.Common;
using BillingManagementSystem.Application.Dtos.StockTransfer;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class StockTransferController(ApplicationDbContext db, ITenantService tenantService) : ControllerBase
    {
        /// <summary>
        /// List items with stock from a specific branch (for selecting items to transfer).
        /// Supports pagination and search.
        /// </summary>
        [HttpGet("items")]
        public async Task<ActionResult<PaginatedResult<TransferItemDto>>> GetItems(
            [FromQuery] int branchId,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            [FromQuery] string? search = null)
        {
            var storeId = tenantService.GetCurrentStoreId();
            if (!storeId.HasValue)
                return Unauthorized();

            var query = db.Items
                .AsNoTracking()
                .Include(i => i.Category)
                .Include(i => i.Variants)
                .Where(i => i.StoreId == storeId && i.BranchId == branchId && i.IsActive);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(i =>
                    i.ItemName.ToLower().Contains(term) ||
                    i.ItemCode.ToLower().Contains(term) ||
                    (i.Barcode != null && i.Barcode.ToLower().Contains(term)));
            }

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderBy(i => i.ItemName)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(i => new TransferItemDto
                {
                    ItemId = i.Id,
                    ItemCode = i.ItemCode,
                    ItemName = i.ItemName,
                    Barcode = i.Barcode,
                    CategoryName = i.Category != null ? i.Category.CategoryName : null,
                    Stock = i.Stock,
                    PurchaseRate = i.PurchaseRate,
                    Unit = i.Unit,
                    Variants = i.Variants != null
                        ? i.Variants.Select(v => new TransferVariantDto
                        {
                            VariantId = v.Id,
                            Name = v.Name,
                            Stock = v.Stock,
                            PurchaseRate = v.PurchaseRate ?? 0
                        }).ToList()
                        : null
                })
                .ToListAsync();

            return Ok(new PaginatedResult<TransferItemDto>
            {
                Data = items,
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            });
        }

        /// <summary>
        /// Create a stock transfer from one branch to another.
        /// Deducts stock from source branch items and adds to destination branch items (matched by ItemCode).
        /// </summary>
        [HttpPost]
        public async Task<ActionResult<StockTransferResponseDto>> Create([FromBody] CreateStockTransferDto dto)
        {
            var storeId = tenantService.GetCurrentStoreId();
            if (!storeId.HasValue)
                return Unauthorized();

            if (dto.FromBranchId == dto.ToBranchId)
                return BadRequest(new { message = "Source and destination branch cannot be the same." });

            if (dto.Items == null || dto.Items.Count == 0)
                return BadRequest(new { message = "At least one item is required." });

            // Validate branches belong to store
            var branches = await db.Branches
                .Where(b => b.StoreId == storeId && (b.Id == dto.FromBranchId || b.Id == dto.ToBranchId))
                .ToDictionaryAsync(b => b.Id);

            if (!branches.ContainsKey(dto.FromBranchId) || !branches.ContainsKey(dto.ToBranchId))
                return BadRequest(new { message = "Invalid branch." });

            using var transaction = await db.Database.BeginTransactionAsync();
            try
            {
                // Load source items
                var fromItemIds = dto.Items.Select(i => i.FromItemId).Distinct().ToList();
                var fromItems = await db.Items
                    .Include(i => i.Variants)
                    .Where(i => i.StoreId == storeId && i.BranchId == dto.FromBranchId && fromItemIds.Contains(i.Id))
                    .ToListAsync();

                var fromItemMap = fromItems.ToDictionary(i => i.Id);

                // Get ItemCodes to match destination items
                var itemCodes = fromItems.Select(i => i.ItemCode).Distinct().ToList();
                var toItems = await db.Items
                    .Include(i => i.Variants)
                    .Where(i => i.StoreId == storeId && i.BranchId == dto.ToBranchId && itemCodes.Contains(i.ItemCode))
                    .ToListAsync();

                var toItemByCode = toItems.ToDictionary(i => i.ItemCode);

                // Generate transfer number
                var transferNo = await GenerateTransferNoAsync(storeId.Value);

                var transfer = new StockTransfer
                {
                    StoreId = storeId,
                    FromBranchId = dto.FromBranchId,
                    ToBranchId = dto.ToBranchId,
                    TransferNo = transferNo,
                    TransferDate = DateTimeHelper.Now(tenantService.GetCountryCode()),
                    Remarks = dto.Remarks,
                    CreatedByUserId = tenantService.GetCurrentUserId(),
                    CreatedAt = DateTimeHelper.Now(tenantService.GetCountryCode())
                };

                var transferItems = new List<StockTransferItem>();

                foreach (var line in dto.Items)
                {
                    if (!fromItemMap.TryGetValue(line.FromItemId, out var fromItem))
                        return BadRequest(new { message = $"Item with ID {line.FromItemId} not found in source branch." });

                    if (line.Quantity <= 0)
                        return BadRequest(new { message = $"Quantity must be greater than 0 for item '{fromItem.ItemName}'." });

                    decimal costRate;
                    string? variantName = null;

                    // Ensure destination item exists (auto-create if missing)
                    if (!toItemByCode.ContainsKey(fromItem.ItemCode))
                    {
                        var newItem = new Item
                        {
                            ItemCode = fromItem.ItemCode,
                            Barcode = fromItem.Barcode,
                            ItemName = fromItem.ItemName,
                            CategoryId = fromItem.CategoryId,
                            ItemClass = fromItem.ItemClass,
                            VariantType = fromItem.VariantType,
                            BaseUnit = fromItem.BaseUnit,
                            HasVariants = fromItem.HasVariants,
                            PurchaseRate = fromItem.PurchaseRate,
                            SalesRate = fromItem.SalesRate,
                            MRP = fromItem.MRP,
                            Stock = 0,
                            Tax = fromItem.Tax,
                            GSTType = fromItem.GSTType,
                            HSNCode = fromItem.HSNCode,
                            RegionalName = fromItem.RegionalName,
                            ManufacturerId = fromItem.ManufacturerId,
                            SalesInclusive = fromItem.SalesInclusive,
                            PurchaseInclusive = fromItem.PurchaseInclusive,
                            Unit = fromItem.Unit,
                            NetWeight = fromItem.NetWeight,
                            Rack = fromItem.Rack,
                            ImageUrl = fromItem.ImageUrl,
                            IsActive = true,
                            StoreId = storeId,
                            BranchId = dto.ToBranchId
                        };

                        // Clone variants if source has them
                        if (fromItem.HasVariants && fromItem.Variants != null && fromItem.Variants.Count > 0)
                        {
                            newItem.Variants = fromItem.Variants.Select(v => new ItemVariant
                            {
                                Name = v.Name,
                                Multiplier = v.Multiplier,
                                Price = v.Price,
                                MRP = v.MRP,
                                SaleRate = v.SaleRate,
                                PurchaseRate = v.PurchaseRate,
                                Tax = v.Tax,
                                Stock = 0,
                                Barcode = v.Barcode,
                                SortOrder = v.SortOrder,
                                IsActive = v.IsActive,
                                StoreId = storeId,
                                BranchId = dto.ToBranchId
                            }).ToList();
                        }

                        db.Items.Add(newItem);
                        await db.SaveChangesAsync(); // Save to get the new item's Id
                        toItemByCode[fromItem.ItemCode] = newItem;
                    }

                    // Handle variant stock
                    if (line.VariantId.HasValue)
                    {
                        var variant = fromItem.Variants?.FirstOrDefault(v => v.Id == line.VariantId.Value);
                        if (variant == null)
                            return BadRequest(new { message = $"Variant ID {line.VariantId} not found for item '{fromItem.ItemName}'." });

                        if (variant.Stock < line.Quantity)
                            return BadRequest(new { message = $"Insufficient stock for variant '{variant.Name}' of '{fromItem.ItemName}'. Available: {variant.Stock}, Requested: {line.Quantity}" });

                        variant.Stock -= line.Quantity;
                        costRate = variant.PurchaseRate ?? 0;
                        variantName = variant.Name;

                        // Add to destination variant
                        var toItem = toItemByCode[fromItem.ItemCode];
                        var toVariant = toItem.Variants?.FirstOrDefault(v => v.Name == variant.Name);
                        if (toVariant != null)
                        {
                            toVariant.Stock += line.Quantity;
                        }
                    }
                    else
                    {
                        if (fromItem.Stock < line.Quantity)
                            return BadRequest(new { message = $"Insufficient stock for '{fromItem.ItemName}'. Available: {fromItem.Stock}, Requested: {line.Quantity}" });

                        fromItem.Stock -= line.Quantity;
                        costRate = fromItem.PurchaseRate;

                        // Add to destination item
                        var toItem = toItemByCode[fromItem.ItemCode];
                        toItem.Stock += line.Quantity;
                    }

                    transferItems.Add(new StockTransferItem
                    {
                        FromItemId = fromItem.Id,
                        ToItemId = toItemByCode[fromItem.ItemCode].Id,
                        ItemName = fromItem.ItemName,
                        ItemCode = fromItem.ItemCode,
                        VariantId = line.VariantId,
                        VariantName = variantName,
                        Quantity = line.Quantity,
                        CostRate = costRate
                    });
                }

                transfer.Items = transferItems;
                db.StockTransfers.Add(transfer);
                await db.SaveChangesAsync();
                await transaction.CommitAsync();

                return Ok(new StockTransferResponseDto
                {
                    Id = transfer.Id,
                    TransferNo = transfer.TransferNo,
                    FromBranchId = transfer.FromBranchId,
                    FromBranchName = branches[dto.FromBranchId].BranchName,
                    ToBranchId = transfer.ToBranchId,
                    ToBranchName = branches[dto.ToBranchId].BranchName,
                    TransferDate = transfer.TransferDate,
                    Remarks = transfer.Remarks,
                    CreatedByUserId = transfer.CreatedByUserId,
                    CreatedAt = transfer.CreatedAt,
                    Items = transferItems.Select(ti => new StockTransferItemResponseDto
                    {
                        Id = ti.Id,
                        FromItemId = ti.FromItemId,
                        ToItemId = ti.ToItemId,
                        ItemName = ti.ItemName,
                        ItemCode = ti.ItemCode,
                        VariantId = ti.VariantId,
                        VariantName = ti.VariantName,
                        Quantity = ti.Quantity,
                        CostRate = ti.CostRate
                    }).ToList()
                });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return StatusCode(500, new { message = "Stock transfer failed.", error = ex.Message });
            }
        }

        /// <summary>
        /// Get stock transfer history (audit). Supports pagination and optional branch filter.
        /// </summary>
        [HttpGet]
        public async Task<ActionResult<PaginatedResult<StockTransferResponseDto>>> GetAll(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            [FromQuery] int? branchId = null,
            [FromQuery] DateTime? fromDate = null,
            [FromQuery] DateTime? toDate = null)
        {
            var storeId = tenantService.GetCurrentStoreId();
            if (!storeId.HasValue)
                return Unauthorized();

            var query = db.StockTransfers
                .AsNoTracking()
                .Include(t => t.Items)
                .Where(t => t.StoreId == storeId);

            if (branchId.HasValue)
                query = query.Where(t => t.FromBranchId == branchId.Value || t.ToBranchId == branchId.Value);

            if (fromDate.HasValue)
                query = query.Where(t => t.TransferDate >= fromDate.Value);

            if (toDate.HasValue)
            {
                var adjustedTo = toDate.Value.TimeOfDay == TimeSpan.Zero
                    ? toDate.Value.Date.AddDays(1).AddTicks(-1)
                    : toDate.Value;
                query = query.Where(t => t.TransferDate <= adjustedTo);
            }

            var totalCount = await query.CountAsync();

            // Load branch names
            var branchIds = await query.Select(t => t.FromBranchId)
                .Union(query.Select(t => t.ToBranchId))
                .Distinct()
                .ToListAsync();

            var branchNames = await db.Branches
                .Where(b => branchIds.Contains(b.Id))
                .ToDictionaryAsync(b => b.Id, b => b.BranchName);

            var transfers = await query
                .OrderByDescending(t => t.TransferDate)
                .ThenByDescending(t => t.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var data = transfers.Select(t => new StockTransferResponseDto
            {
                Id = t.Id,
                TransferNo = t.TransferNo,
                FromBranchId = t.FromBranchId,
                FromBranchName = branchNames.GetValueOrDefault(t.FromBranchId),
                ToBranchId = t.ToBranchId,
                ToBranchName = branchNames.GetValueOrDefault(t.ToBranchId),
                TransferDate = t.TransferDate,
                Remarks = t.Remarks,
                CreatedByUserId = t.CreatedByUserId,
                CreatedAt = t.CreatedAt,
                Items = t.Items.Select(ti => new StockTransferItemResponseDto
                {
                    Id = ti.Id,
                    FromItemId = ti.FromItemId,
                    ToItemId = ti.ToItemId,
                    ItemName = ti.ItemName,
                    ItemCode = ti.ItemCode,
                    VariantId = ti.VariantId,
                    VariantName = ti.VariantName,
                    Quantity = ti.Quantity,
                    CostRate = ti.CostRate
                }).ToList()
            }).ToList();

            return Ok(new PaginatedResult<StockTransferResponseDto>
            {
                Data = data,
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            });
        }

        /// <summary>
        /// Get a single stock transfer by ID.
        /// </summary>
        [HttpGet("{id}")]
        public async Task<ActionResult<StockTransferResponseDto>> GetById(int id)
        {
            var storeId = tenantService.GetCurrentStoreId();
            if (!storeId.HasValue)
                return Unauthorized();

            var transfer = await db.StockTransfers
                .AsNoTracking()
                .Include(t => t.Items)
                .FirstOrDefaultAsync(t => t.Id == id && t.StoreId == storeId);

            if (transfer == null)
                return NotFound(new { message = "Stock transfer not found." });

            var branchNames = await db.Branches
                .Where(b => b.Id == transfer.FromBranchId || b.Id == transfer.ToBranchId)
                .ToDictionaryAsync(b => b.Id, b => b.BranchName);

            return Ok(new StockTransferResponseDto
            {
                Id = transfer.Id,
                TransferNo = transfer.TransferNo,
                FromBranchId = transfer.FromBranchId,
                FromBranchName = branchNames.GetValueOrDefault(transfer.FromBranchId),
                ToBranchId = transfer.ToBranchId,
                ToBranchName = branchNames.GetValueOrDefault(transfer.ToBranchId),
                TransferDate = transfer.TransferDate,
                Remarks = transfer.Remarks,
                CreatedByUserId = transfer.CreatedByUserId,
                CreatedAt = transfer.CreatedAt,
                Items = transfer.Items.Select(ti => new StockTransferItemResponseDto
                {
                    Id = ti.Id,
                    FromItemId = ti.FromItemId,
                    ToItemId = ti.ToItemId,
                    ItemName = ti.ItemName,
                    ItemCode = ti.ItemCode,
                    VariantId = ti.VariantId,
                    VariantName = ti.VariantName,
                    Quantity = ti.Quantity,
                    CostRate = ti.CostRate
                }).ToList()
            });
        }

        private async Task<string> GenerateTransferNoAsync(int storeId)
        {
            var maxNo = await db.StockTransfers
                .Where(t => t.StoreId == storeId)
                .MaxAsync(t => (int?)t.Id) ?? 0;
            return $"ST{maxNo + 1}";
        }
    }
}
