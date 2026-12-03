using BillingManagementSystem.Application.Dtos.Kot;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Application.Services
{
    public class ItemOrderTypePriceService : IItemOrderTypePriceService
    {
        private readonly ApplicationDbContext _db;
        private readonly ITenantService _tenantService;

        public ItemOrderTypePriceService(ApplicationDbContext db, ITenantService tenantService)
        {
            _db = db;
            _tenantService = tenantService;
        }

        public async Task<BulkPriceUpdateResultDto> BulkUpdatePricesAsync(BulkUpdateItemOrderTypePriceDto dto)
        {
            var result = new BulkPriceUpdateResultDto
            {
                TotalItems = dto.Items.Count
            };

            int? storeId = _tenantService.GetCurrentStoreId();
            int? branchId = dto.BranchId ?? _tenantService.GetCurrentBranchId();

            // Validate order type exists
            var orderType = await _db.OrderTypes.FindAsync(dto.OrderTypeId);
            if (orderType == null)
            {
                result.Success = false;
                result.Message = $"Order type with ID {dto.OrderTypeId} not found.";
                return result;
            }

            // Separate variant-level entries from parent-level entries.
            // VariantId 0 (or null) means the base item, treat as parent-level.
            var variantEntries = dto.Items.Where(i => i.VariantId.HasValue && i.VariantId.Value > 0).ToList();
            var parentEntries = dto.Items.Where(i => !i.VariantId.HasValue || i.VariantId.Value == 0).ToList();

            // Get all item IDs from request
            var itemIds = dto.Items.Select(i => i.ItemId).Distinct().ToList();

            // Validate items exist
            var existingItems = await _db.Items
                .Where(i => itemIds.Contains(i.Id))
                .ToDictionaryAsync(i => i.Id, i => i);

            // Get ALL existing price overrides for this order type + branch (parent + variant)
            var existingPricesList = await _db.ItemOrderTypePrices
                .Where(p => p.OrderTypeId == dto.OrderTypeId
                         && itemIds.Contains(p.ItemId)
                         && p.BranchId == branchId)
                .ToListAsync();
            // Parent overrides: VariantId == null
            var parentPrices = existingPricesList
                .Where(p => p.VariantId == null)
                .ToDictionary(p => p.ItemId, p => p);
            // Variant overrides: VariantId != null
            var variantPrices = existingPricesList
                .Where(p => p.VariantId != null)
                .ToDictionary(p => p.VariantId!.Value, p => p);

            // Load variants for validation
            var allVariants = await _db.ItemVariants
                .Where(v => itemIds.Contains(v.ItemId) && v.IsActive)
                .ToListAsync();
            var variantsById = allVariants.ToDictionary(v => v.Id, v => v);

            using var transaction = await _db.Database.BeginTransactionAsync();
            try
            {
                // Process parent-level entries
                foreach (var entry in parentEntries)
                {
                    if (!existingItems.TryGetValue(entry.ItemId, out var item))
                    {
                        result.Errors++;
                        result.Details.Add(new PriceUpdateDetail
                        {
                            ItemId = entry.ItemId,
                            Status = "error",
                            Reason = "Item not found."
                        });
                        continue;
                    }

                    if (parentPrices.TryGetValue(entry.ItemId, out var existing))
                    {
                        existing.SalesRate = entry.SalesRate;
                        existing.MRP = entry.MRP;
                        existing.Tax = entry.Tax;
                        existing.GSTType = entry.GSTType;
                        existing.SalesInclusive = entry.SalesInclusive;

                        result.Updated++;
                        result.Details.Add(new PriceUpdateDetail
                        {
                            ItemId = entry.ItemId,
                            ItemName = item.ItemName,
                            Status = "updated"
                        });
                    }
                    else
                    {
                        var newPrice = new ItemOrderTypePrice
                        {
                            ItemId = entry.ItemId,
                            VariantId = null,
                            OrderTypeId = dto.OrderTypeId,
                            SalesRate = entry.SalesRate,
                            MRP = entry.MRP,
                            Tax = entry.Tax,
                            GSTType = entry.GSTType,
                            SalesInclusive = entry.SalesInclusive,
                            StoreId = storeId,
                            BranchId = branchId
                        };
                        _db.ItemOrderTypePrices.Add(newPrice);

                        result.Created++;
                        result.Details.Add(new PriceUpdateDetail
                        {
                            ItemId = entry.ItemId,
                            ItemName = item.ItemName,
                            Status = "created"
                        });
                    }
                }

                // Process variant-level entries → store in ItemOrderTypePrice (NOT in ItemVariant)
                foreach (var entry in variantEntries)
                {
                    if (!variantsById.TryGetValue(entry.VariantId!.Value, out var variant))
                    {
                        result.Errors++;
                        result.Details.Add(new PriceUpdateDetail
                        {
                            ItemId = entry.ItemId,
                            Status = "error",
                            Reason = $"Variant with ID {entry.VariantId} not found."
                        });
                        continue;
                    }

                    var itemName = existingItems.TryGetValue(entry.ItemId, out var parentItem)
                        ? $"{parentItem.ItemName} ({variant.Name})"
                        : variant.Name;

                    if (variantPrices.TryGetValue(entry.VariantId!.Value, out var existingVarPrice))
                    {
                        existingVarPrice.SalesRate = entry.SalesRate;
                        existingVarPrice.MRP = entry.MRP;
                        existingVarPrice.Tax = entry.Tax;
                        existingVarPrice.GSTType = entry.GSTType;
                        existingVarPrice.SalesInclusive = entry.SalesInclusive;

                        result.Updated++;
                        result.Details.Add(new PriceUpdateDetail
                        {
                            ItemId = entry.ItemId,
                            ItemName = itemName,
                            Status = "updated"
                        });
                    }
                    else
                    {
                        _db.ItemOrderTypePrices.Add(new ItemOrderTypePrice
                        {
                            ItemId = entry.ItemId,
                            VariantId = entry.VariantId,
                            OrderTypeId = dto.OrderTypeId,
                            SalesRate = entry.SalesRate,
                            MRP = entry.MRP,
                            Tax = entry.Tax,
                            GSTType = entry.GSTType,
                            SalesInclusive = entry.SalesInclusive,
                            StoreId = storeId,
                            BranchId = branchId
                        });

                        result.Created++;
                        result.Details.Add(new PriceUpdateDetail
                        {
                            ItemId = entry.ItemId,
                            ItemName = itemName,
                            Status = "created"
                        });
                    }
                }

                await _db.SaveChangesAsync();
                await transaction.CommitAsync();

                result.Success = true;
                result.Message = $"Bulk price update completed. Created: {result.Created}, Updated: {result.Updated}, Errors: {result.Errors}.";
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                result.Success = false;
                result.Message = $"Bulk price update failed: {ex.Message}";
            }

            return result;
        }

        public async Task<BulkPriceUpdateResultDto> BulkUpdateAllItemsPriceAsync(BulkUpdateAllItemsPriceDto dto)
        {
            var result = new BulkPriceUpdateResultDto();

            int? storeId = _tenantService.GetCurrentStoreId();
            int? branchId = dto.BranchId ?? _tenantService.GetCurrentBranchId();

            // Validate order type exists
            var orderType = await _db.OrderTypes.FindAsync(dto.OrderTypeId);
            if (orderType == null)
            {
                result.Success = false;
                result.Message = $"Order type with ID {dto.OrderTypeId} not found.";
                return result;
            }

            // Get all active KOT items (ItemClass = General)
            var allItems = await _db.Items
                .Where(i => i.ItemClass == Domain.Enums.ItemClass.General
                         && i.IsActive
                         && i.BranchId == branchId)
                .ToListAsync();

            result.TotalItems = allItems.Count;

            if (!allItems.Any())
            {
                result.Success = false;
                result.Message = "No active KOT items found for this branch.";
                return result;
            }

            var itemIds = allItems.Select(i => i.Id).ToList();

            // Get ALL existing price overrides (parent + variant)
            var existingPricesList = await _db.ItemOrderTypePrices
                .Where(p => p.OrderTypeId == dto.OrderTypeId
                         && itemIds.Contains(p.ItemId)
                         && p.BranchId == branchId)
                .ToListAsync();
            var parentPrices = existingPricesList
                .Where(p => p.VariantId == null)
                .ToDictionary(p => p.ItemId, p => p);
            var variantPrices = existingPricesList
                .Where(p => p.VariantId != null)
                .ToDictionary(p => p.VariantId!.Value, p => p);

            // Load variants for all items
            var allVariants = await _db.ItemVariants
                .Where(v => itemIds.Contains(v.ItemId) && v.IsActive)
                .ToListAsync();
            var variantsByItem = allVariants.GroupBy(v => v.ItemId)
                .ToDictionary(g => g.Key, g => g.ToList());

            decimal multiplier = 1 + (dto.AdjustmentPercent / 100m);

            using var transaction = await _db.Database.BeginTransactionAsync();
            try
            {
                foreach (var item in allItems)
                {
                    decimal adjustedRate = Math.Round(item.SalesRate * multiplier, 2);
                    decimal adjustedMRP = Math.Round(item.MRP * multiplier, 2);

                    if (parentPrices.TryGetValue(item.Id, out var existing))
                    {
                        existing.SalesRate = adjustedRate;
                        existing.MRP = adjustedMRP;
                        existing.Tax = item.Tax;
                        existing.GSTType = item.GSTType;
                        existing.SalesInclusive = item.SalesInclusive;

                        result.Updated++;
                    }
                    else
                    {
                        _db.ItemOrderTypePrices.Add(new ItemOrderTypePrice
                        {
                            ItemId = item.Id,
                            VariantId = null,
                            OrderTypeId = dto.OrderTypeId,
                            SalesRate = adjustedRate,
                            MRP = adjustedMRP,
                            Tax = item.Tax,
                            GSTType = item.GSTType,
                            SalesInclusive = item.SalesInclusive,
                            StoreId = storeId,
                            BranchId = branchId
                        });

                        result.Created++;
                    }

                    result.Details.Add(new PriceUpdateDetail
                    {
                        ItemId = item.Id,
                        ItemName = item.ItemName,
                        Status = parentPrices.ContainsKey(item.Id) ? "updated" : "created"
                    });

                    // Create/update variant-level overrides for this order type
                    if (variantsByItem.TryGetValue(item.Id, out var variants))
                    {
                        foreach (var variant in variants)
                        {
                            var vSaleRate = variant.SaleRate.HasValue
                                ? Math.Round(variant.SaleRate.Value * multiplier, 2)
                                : adjustedRate;
                            var vMrp = variant.MRP.HasValue
                                ? Math.Round(variant.MRP.Value * multiplier, 2)
                                : adjustedMRP;
                            var vTax = (variant.Tax.HasValue && variant.Tax.Value > 0) ? variant.Tax.Value : item.Tax;

                            if (variantPrices.TryGetValue(variant.Id, out var existingVarPrice))
                            {
                                existingVarPrice.SalesRate = vSaleRate;
                                existingVarPrice.MRP = vMrp;
                                existingVarPrice.Tax = vTax;
                                existingVarPrice.GSTType = item.GSTType;
                                existingVarPrice.SalesInclusive = item.SalesInclusive;
                            }
                            else
                            {
                                _db.ItemOrderTypePrices.Add(new ItemOrderTypePrice
                                {
                                    ItemId = item.Id,
                                    VariantId = variant.Id,
                                    OrderTypeId = dto.OrderTypeId,
                                    SalesRate = vSaleRate,
                                    MRP = vMrp,
                                    Tax = vTax,
                                    GSTType = item.GSTType,
                                    SalesInclusive = item.SalesInclusive,
                                    StoreId = storeId,
                                    BranchId = branchId
                                });
                            }
                        }
                    }
                }

                await _db.SaveChangesAsync();
                await transaction.CommitAsync();

                result.Success = true;
                result.Message = $"All items price updated for order type '{orderType.Name}' with {dto.AdjustmentPercent}% adjustment. Created: {result.Created}, Updated: {result.Updated}.";
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                result.Success = false;
                result.Message = $"Bulk price update failed: {ex.Message}";
            }

            return result;
        }

        public async Task<List<ItemOrderTypePriceDto>> GetPricesByOrderTypeAsync(int orderTypeId, int? branchId = null)
        {
            branchId ??= _tenantService.GetCurrentBranchId();

            var prices = await _db.ItemOrderTypePrices
                .Include(p => p.Item)
                .Include(p => p.Variant)
                .Include(p => p.OrderType)
                .Where(p => p.OrderTypeId == orderTypeId && p.BranchId == branchId)
                .Select(p => new
                {
                    p.Id,
                    p.ItemId,
                    p.VariantId,
                    ItemName = p.Item.ItemName,
                    ItemCode = p.Item.ItemCode,
                    VariantName = p.Variant != null ? p.Variant.Name : null,
                    p.OrderTypeId,
                    OrderTypeName = p.OrderType.Name,
                    p.SalesRate,
                    p.MRP,
                    p.Tax,
                    p.GSTType,
                    p.SalesInclusive,
                    OriginalSalesRate = p.VariantId != null && p.Variant != null
                        ? (p.Variant.SaleRate ?? p.Item.SalesRate)
                        : p.Item.SalesRate,
                    OriginalMRP = p.VariantId != null && p.Variant != null
                        ? (p.Variant.MRP ?? p.Item.MRP)
                        : p.Item.MRP
                })
                .ToListAsync();

            return prices.Select(p => new ItemOrderTypePriceDto
            {
                Id = p.Id,
                ItemId = p.ItemId,
                VariantId = p.VariantId,
                ItemName = p.ItemName,
                VariantName = p.VariantName,
                ItemCode = p.ItemCode,
                OrderTypeId = p.OrderTypeId,
                OrderTypeName = p.OrderTypeName,
                SalesRate = p.SalesRate,
                MRP = p.MRP,
                Tax = p.Tax,
                GSTType = p.GSTType,
                SalesInclusive = p.SalesInclusive,
                GstInSalesRate = p.SalesInclusive
                    ? p.SalesRate
                    : Math.Round(p.SalesRate * (1 + p.Tax / 100m), 2),
                OriginalSalesRate = p.OriginalSalesRate,
                OriginalMRP = p.OriginalMRP
            }).ToList();
        }

        public async Task<ItemOrderTypePriceDto?> GetPriceAsync(int itemId, int orderTypeId, int? branchId = null)
        {
            branchId ??= _tenantService.GetCurrentBranchId();

            var p = await _db.ItemOrderTypePrices
                .Include(p => p.Item)
                .Include(p => p.Variant)
                .Include(p => p.OrderType)
                .Where(p => p.ItemId == itemId && p.OrderTypeId == orderTypeId && p.BranchId == branchId)
                .Select(p => new
                {
                    p.Id,
                    p.ItemId,
                    p.VariantId,
                    ItemName = p.Item.ItemName,
                    ItemCode = p.Item.ItemCode,
                    VariantName = p.Variant != null ? p.Variant.Name : (string?)null,
                    p.OrderTypeId,
                    OrderTypeName = p.OrderType.Name,
                    p.SalesRate,
                    p.MRP,
                    p.Tax,
                    p.GSTType,
                    p.SalesInclusive,
                    OriginalSalesRate = p.VariantId != null && p.Variant != null
                        ? (p.Variant.SaleRate ?? p.Item.SalesRate)
                        : p.Item.SalesRate,
                    OriginalMRP = p.VariantId != null && p.Variant != null
                        ? (p.Variant.MRP ?? p.Item.MRP)
                        : p.Item.MRP
                })
                .FirstOrDefaultAsync();

            if (p == null) return null;

            return new ItemOrderTypePriceDto
            {
                Id = p.Id,
                ItemId = p.ItemId,
                VariantId = p.VariantId,
                ItemName = p.ItemName,
                VariantName = p.VariantName,
                ItemCode = p.ItemCode,
                OrderTypeId = p.OrderTypeId,
                OrderTypeName = p.OrderTypeName,
                SalesRate = p.SalesRate,
                MRP = p.MRP,
                Tax = p.Tax,
                GSTType = p.GSTType,
                SalesInclusive = p.SalesInclusive,
                GstInSalesRate = p.SalesInclusive
                    ? p.SalesRate
                    : Math.Round(p.SalesRate * (1 + p.Tax / 100m), 2),
                OriginalSalesRate = p.OriginalSalesRate,
                OriginalMRP = p.OriginalMRP
            };
        }

        public async Task<bool> DeletePriceAsync(int id)
        {
            var price = await _db.ItemOrderTypePrices.FindAsync(id);
            if (price == null) return false;

            _db.ItemOrderTypePrices.Remove(price);
            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<bool> DeletePricesByOrderTypeAsync(int orderTypeId, int? branchId = null)
        {
            branchId ??= _tenantService.GetCurrentBranchId();

            var prices = await _db.ItemOrderTypePrices
                .Where(p => p.OrderTypeId == orderTypeId && p.BranchId == branchId)
                .ToListAsync();

            if (!prices.Any()) return false;

            _db.ItemOrderTypePrices.RemoveRange(prices);
            await _db.SaveChangesAsync();
            return true;
        }
    }
}
