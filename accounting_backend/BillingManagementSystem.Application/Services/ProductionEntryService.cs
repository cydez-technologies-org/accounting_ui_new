using BillingManagementSystem.Application.Dtos.Common;
using BillingManagementSystem.Application.Dtos.ProductionEntry;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Domain.Helpers;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace BillingManagementSystem.Application.Services
{
    public class ProductionEntryService : IProductionEntryService
    {
        private readonly IProductionEntryRepository _repository;
        private readonly ITenantService _tenantService;
        private readonly ApplicationDbContext _context;

        public ProductionEntryService(IProductionEntryRepository repository, ITenantService tenantService, ApplicationDbContext context)
        {
            _repository = repository;
            _tenantService = tenantService;
            _context = context;
        }

        public async Task<PaginatedResult<ProductionEntryDto>> GetAllAsync(int page, int pageSize, string? search = null)
        {
            var (items, totalCount) = await _repository.GetAllAsync(page, pageSize, search);
            return new PaginatedResult<ProductionEntryDto>
            {
                Data = items.Select(MapToDto).ToList(),
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            };
        }

        public async Task<ProductionEntryDto?> GetByIdAsync(int id)
        {
            var entity = await _repository.GetByIdAsync(id);
            return entity == null ? null : MapToDto(entity);
        }

        public async Task<ProductionEntryDto> CreateAsync(CreateProductionEntryDto dto)
        {
            int? branchId = dto.BranchId ?? _tenantService.GetCurrentBranchId();
            var peNumber = await GeneratePENumberAsync();

            var entity = new ProductionEntry
            {
                StoreId = _tenantService.GetCurrentStoreId(),
                BranchId = branchId,
                PENumber = peNumber,
                Date = dto.Date,
                Reference = dto.Reference,
                BOMId = dto.BOMId,
                CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                FinalProductItems = new List<ProductionFinalProductItem>(),
                RawMaterialItems = new List<ProductionRawMaterialItem>()
            };

            foreach (var fpDto in dto.FinalProductItems)
            {
                var item = await _context.Items
                    .Include(i => i.Variants)
                    .FirstOrDefaultAsync(i => i.Id == fpDto.ItemId);

                if (item != null)
                {
                    decimal currentStock = AddStock(item, fpDto.VariantId, fpDto.Qty, fpDto.Multiplier);
                    await _context.SaveChangesAsync();

                    entity.FinalProductItems.Add(new ProductionFinalProductItem
                    {
                        ItemId = fpDto.ItemId,
                        VariantId = fpDto.VariantId,
                        Qty = fpDto.Qty,
                        PurchaseRate = fpDto.PurchaseRate,
                        CurrentStock = currentStock,
                        Multiplier = fpDto.Multiplier
                    });
                }
            }

            foreach (var rmDto in dto.RawMaterialItems)
            {
                var item = await _context.Items
                    .Include(i => i.Variants)
                    .FirstOrDefaultAsync(i => i.Id == rmDto.ItemId);

                if (item != null)
                {
                    decimal currentStock = DeductStock(item, rmDto.VariantId, rmDto.Qty, rmDto.Multiplier);
                    await _context.SaveChangesAsync();

                    entity.RawMaterialItems.Add(new ProductionRawMaterialItem
                    {
                        ItemId = rmDto.ItemId,
                        VariantId = rmDto.VariantId,
                        Qty = rmDto.Qty,
                        PurchaseRate = rmDto.PurchaseRate,
                        CurrentStock = currentStock,
                        Multiplier = rmDto.Multiplier
                    });
                }
            }

            await _repository.AddAsync(entity);
            return await GetByIdAsync(entity.Id) ?? throw new Exception("Failed to create production entry");
        }

        public async Task<ProductionEntryDto> UpdateAsync(int id, CreateProductionEntryDto dto)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity == null)
                throw new Exception($"Production entry with id {id} not found");

            foreach (var oldFp in entity.FinalProductItems)
            {
                var item = await _context.Items.Include(i => i.Variants).FirstOrDefaultAsync(i => i.Id == oldFp.ItemId);
                if (item != null)
                    RestoreAddedStock(item, oldFp.VariantId, oldFp.Qty, oldFp.Multiplier);
            }

            foreach (var oldRm in entity.RawMaterialItems)
            {
                var item = await _context.Items.Include(i => i.Variants).FirstOrDefaultAsync(i => i.Id == oldRm.ItemId);
                if (item != null)
                    RestoreDeductedStock(item, oldRm.VariantId, oldRm.Qty, oldRm.Multiplier);
            }
            await _context.SaveChangesAsync();

            entity.Date = dto.Date;
            entity.Reference = dto.Reference;
            entity.BOMId = dto.BOMId;
            entity.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
            entity.FinalProductItems.Clear();
            entity.RawMaterialItems.Clear();

            foreach (var fpDto in dto.FinalProductItems)
            {
                var item = await _context.Items.Include(i => i.Variants).FirstOrDefaultAsync(i => i.Id == fpDto.ItemId);
                if (item != null)
                {
                    decimal currentStock = AddStock(item, fpDto.VariantId, fpDto.Qty, fpDto.Multiplier);
                    entity.FinalProductItems.Add(new ProductionFinalProductItem
                    {
                        ProductionEntryId = id,
                        ItemId = fpDto.ItemId,
                        VariantId = fpDto.VariantId,
                        Qty = fpDto.Qty,
                        PurchaseRate = fpDto.PurchaseRate,
                        CurrentStock = currentStock,
                        Multiplier = fpDto.Multiplier
                    });
                }
            }

            foreach (var rmDto in dto.RawMaterialItems)
            {
                var item = await _context.Items.Include(i => i.Variants).FirstOrDefaultAsync(i => i.Id == rmDto.ItemId);
                if (item != null)
                {
                    decimal currentStock = DeductStock(item, rmDto.VariantId, rmDto.Qty, rmDto.Multiplier);
                    entity.RawMaterialItems.Add(new ProductionRawMaterialItem
                    {
                        ProductionEntryId = id,
                        ItemId = rmDto.ItemId,
                        VariantId = rmDto.VariantId,
                        Qty = rmDto.Qty,
                        PurchaseRate = rmDto.PurchaseRate,
                        CurrentStock = currentStock,
                        Multiplier = rmDto.Multiplier
                    });
                }
            }
            await _context.SaveChangesAsync();

            await _repository.UpdateAsync(entity);
            return await GetByIdAsync(entity.Id) ?? throw new Exception("Failed to update production entry");
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity == null) return false;

            foreach (var fp in entity.FinalProductItems)
            {
                var item = await _context.Items.Include(i => i.Variants).FirstOrDefaultAsync(i => i.Id == fp.ItemId);
                if (item != null)
                    RestoreAddedStock(item, fp.VariantId, fp.Qty, fp.Multiplier);
            }

            foreach (var rm in entity.RawMaterialItems)
            {
                var item = await _context.Items.Include(i => i.Variants).FirstOrDefaultAsync(i => i.Id == rm.ItemId);
                if (item != null)
                    RestoreDeductedStock(item, rm.VariantId, rm.Qty, rm.Multiplier);
            }
            await _context.SaveChangesAsync();

            await _repository.DeleteAsync(entity);
            return true;
        }

        public async Task<string> GeneratePENumberAsync()
        {
            var (allEntries, _) = await _repository.GetAllAsync(1, int.MaxValue);
            int max = 0;
            foreach (var entry in allEntries)
            {
                if (entry.PENumber.StartsWith("PE") && entry.PENumber.Length > 2)
                {
                    if (int.TryParse(entry.PENumber.Substring(2), out int num) && num > max)
                        max = num;
                }
            }
            return $"PE{(max + 1).ToString().PadLeft(2, '0')}";
        }

        private decimal AddStock(Item item, int? variantId, decimal qty, decimal multiplier)
        {
            if (item.HasVariants && variantId.HasValue)
            {
                if (item.VariantType == Domain.Enums.VariantType.Qty)
                {
                    item.Stock += qty * multiplier;
                    return item.Stock;
                }
                else if (item.VariantType == Domain.Enums.VariantType.Feature)
                {
                    var variant = item.Variants.FirstOrDefault(v => v.Id == variantId.Value);
                    if (variant != null) { variant.Stock += qty; return variant.Stock; }
                }
            }
            else
            {
                item.Stock += qty;
                return item.Stock;
            }
            return item.Stock;
        }

        private decimal DeductStock(Item item, int? variantId, decimal qty, decimal multiplier)
        {
            if (item.HasVariants && variantId.HasValue)
            {
                if (item.VariantType == Domain.Enums.VariantType.Qty)
                {
                    item.Stock -= qty * multiplier;
                    return item.Stock;
                }
                else if (item.VariantType == Domain.Enums.VariantType.Feature)
                {
                    var variant = item.Variants.FirstOrDefault(v => v.Id == variantId.Value);
                    if (variant != null) { variant.Stock -= qty; return variant.Stock; }
                }
            }
            else
            {
                item.Stock -= qty;
                return item.Stock;
            }
            return item.Stock;
        }

        private void RestoreAddedStock(Item item, int? variantId, decimal qty, decimal multiplier)
        {
            if (item.HasVariants && variantId.HasValue)
            {
                if (item.VariantType == Domain.Enums.VariantType.Qty)
                    item.Stock -= qty * multiplier;
                else if (item.VariantType == Domain.Enums.VariantType.Feature)
                {
                    var variant = item.Variants.FirstOrDefault(v => v.Id == variantId.Value);
                    if (variant != null) variant.Stock -= qty;
                }
            }
            else
            {
                item.Stock -= qty;
            }
        }

        private void RestoreDeductedStock(Item item, int? variantId, decimal qty, decimal multiplier)
        {
            if (item.HasVariants && variantId.HasValue)
            {
                if (item.VariantType == Domain.Enums.VariantType.Qty)
                    item.Stock += qty * multiplier;
                else if (item.VariantType == Domain.Enums.VariantType.Feature)
                {
                    var variant = item.Variants.FirstOrDefault(v => v.Id == variantId.Value);
                    if (variant != null) variant.Stock += qty;
                }
            }
            else
            {
                item.Stock += qty;
            }
        }

        private ProductionEntryDto MapToDto(ProductionEntry entity)
        {
            return new ProductionEntryDto
            {
                Id = entity.Id,
                PENumber = entity.PENumber,
                Date = entity.Date,
                Reference = entity.Reference,
                BOMId = entity.BOMId,
                BOMName = entity.BOM?.Name,
                BranchId = entity.BranchId,
                BranchName = entity.Branch?.BranchName,
                FinalProductItems = entity.FinalProductItems.Select(fp => new ProductionFinalProductItemDto
                {
                    Id = fp.Id,
                    ItemId = fp.ItemId,
                    ItemName = fp.Item?.ItemName ?? string.Empty,
                    Unit = fp.Item?.Unit,
                    VariantId = fp.VariantId,
                    VariantName = fp.VariantId.HasValue ? fp.Item?.Variants?.FirstOrDefault(v => v.Id == fp.VariantId)?.Name : null,
                    Qty = fp.Qty,
                    PurchaseRate = fp.PurchaseRate,
                    CurrentStock = fp.CurrentStock,
                    Multiplier = fp.Multiplier
                }).ToList(),
                RawMaterialItems = entity.RawMaterialItems.Select(rm => new ProductionRawMaterialItemDto
                {
                    Id = rm.Id,
                    ItemId = rm.ItemId,
                    ItemName = rm.Item?.ItemName ?? string.Empty,
                    Unit = rm.Item?.Unit,
                    VariantId = rm.VariantId,
                    VariantName = rm.VariantId.HasValue ? rm.Item?.Variants?.FirstOrDefault(v => v.Id == rm.VariantId)?.Name : null,
                    Qty = rm.Qty,
                    PurchaseRate = rm.PurchaseRate,
                    CurrentStock = rm.CurrentStock,
                    Multiplier = rm.Multiplier
                }).ToList(),
                CreatedAt = entity.CreatedAt,
                UpdatedAt = entity.UpdatedAt
            };
        }
    }
}
