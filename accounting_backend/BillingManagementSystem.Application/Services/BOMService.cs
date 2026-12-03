using BillingManagementSystem.Application.Dtos.BOM;
using BillingManagementSystem.Application.Dtos.Common;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Domain.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace BillingManagementSystem.Application.Services
{
    public class BOMService : IBOMService
    {
        private readonly IBOMRepository _repository;
        private readonly ITenantService _tenantService;

        public BOMService(IBOMRepository repository, ITenantService tenantService)
        {
            _repository = repository;
            _tenantService = tenantService;
        }

        public async Task<PaginatedResult<BOMDto>> GetAllAsync(int page, int pageSize, string? search = null)
        {
            var (items, totalCount) = await _repository.GetAllAsync(page, pageSize, search);
            return new PaginatedResult<BOMDto>
            {
                Data = items.Select(MapToDto).ToList(),
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            };
        }

        public async Task<BOMDto?> GetByIdAsync(int id)
        {
            var entity = await _repository.GetByIdAsync(id);
            return entity == null ? null : MapToDto(entity);
        }

        public async Task<BOMDto?> GetByItemAsync(int itemId, int? variantId)
        {
            var entity = await _repository.GetByItemAsync(itemId, variantId);
            return entity == null ? null : MapToDto(entity);
        }

        public async Task<BOMDto> CreateAsync(CreateBOMDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Name))
                throw new ArgumentException("BOM name is required");

            var storeId = _tenantService.GetCurrentStoreId();
            int? branchId = dto.BranchId ?? _tenantService.GetCurrentBranchId();

            var (existing, _) = await _repository.GetAllAsync(1, 1, dto.Name.Trim());
            if (existing.Any(b => b.Name.Equals(dto.Name.Trim(), StringComparison.OrdinalIgnoreCase) && b.StoreId == storeId))
                throw new ArgumentException("A BOM with this name already exists");

            var entity = new BOM
            {
                StoreId = storeId,
                BranchId = branchId,
                Name = dto.Name.Trim(),
                CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                FinalProducts = dto.FinalProducts.Select(fp => new BOMFinalProduct
                {
                    ItemId = fp.ItemId,
                    VariantId = fp.VariantId,
                    Qty = fp.Qty,
                    PurchaseRate = fp.PurchaseRate
                }).ToList(),
                RawMaterials = dto.RawMaterials.Select(rm => new BOMRawMaterial
                {
                    ItemId = rm.ItemId,
                    VariantId = rm.VariantId,
                    Qty = rm.Qty,
                    PurchaseRate = rm.PurchaseRate
                }).ToList()
            };

            await _repository.AddAsync(entity);
            return await GetByIdAsync(entity.Id) ?? throw new Exception("Failed to create BOM");
        }

        public async Task<BOMDto> UpdateAsync(int id, CreateBOMDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Name))
                throw new ArgumentException("BOM name is required");

            var entity = await _repository.GetByIdAsync(id);
            if (entity == null)
                throw new Exception($"BOM with id {id} not found");

            var (existing, _) = await _repository.GetAllAsync(1, 1, dto.Name.Trim());
            if (existing.Any(b => b.Id != id && b.Name.Equals(dto.Name.Trim(), StringComparison.OrdinalIgnoreCase) && b.StoreId == entity.StoreId))
                throw new ArgumentException("A BOM with this name already exists");

            entity.Name = dto.Name.Trim();
            entity.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

            entity.FinalProducts.Clear();
            entity.FinalProducts = dto.FinalProducts.Select(fp => new BOMFinalProduct
            {
                BOMId = id,
                ItemId = fp.ItemId,
                VariantId = fp.VariantId,
                Qty = fp.Qty,
                PurchaseRate = fp.PurchaseRate
            }).ToList();

            entity.RawMaterials.Clear();
            entity.RawMaterials = dto.RawMaterials.Select(rm => new BOMRawMaterial
            {
                BOMId = id,
                ItemId = rm.ItemId,
                VariantId = rm.VariantId,
                Qty = rm.Qty,
                PurchaseRate = rm.PurchaseRate
            }).ToList();

            await _repository.UpdateAsync(entity);
            return await GetByIdAsync(entity.Id) ?? throw new Exception("Failed to update BOM");
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity == null) return false;
            await _repository.DeleteAsync(entity);
            return true;
        }

        private BOMDto MapToDto(BOM entity)
        {
            return new BOMDto
            {
                Id = entity.Id,
                Name = entity.Name,
                BranchId = entity.BranchId,
                BranchName = entity.Branch?.BranchName,
                FinalProducts = entity.FinalProducts.Select(fp => new BOMFinalProductDto
                {
                    Id = fp.Id,
                    ItemId = fp.ItemId,
                    ItemName = fp.Item?.ItemName ?? string.Empty,
                    VariantId = fp.VariantId,
                    VariantName = fp.VariantId.HasValue ? fp.Item?.Variants?.FirstOrDefault(v => v.Id == fp.VariantId)?.Name : null,
                    Qty = fp.Qty,
                    PurchaseRate = fp.PurchaseRate
                }).ToList(),
                RawMaterials = entity.RawMaterials.Select(rm => new BOMRawMaterialDto
                {
                    Id = rm.Id,
                    ItemId = rm.ItemId,
                    ItemName = rm.Item?.ItemName ?? string.Empty,
                    VariantId = rm.VariantId,
                    VariantName = rm.VariantId.HasValue ? rm.Item?.Variants?.FirstOrDefault(v => v.Id == rm.VariantId)?.Name : null,
                    Qty = rm.Qty,
                    PurchaseRate = rm.PurchaseRate
                }).ToList(),
                CreatedAt = entity.CreatedAt,
                UpdatedAt = entity.UpdatedAt
            };
        }
    }
}
