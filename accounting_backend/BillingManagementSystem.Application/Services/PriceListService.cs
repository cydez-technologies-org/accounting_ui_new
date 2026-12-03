using BillingManagementSystem.Application.Dtos.PriceList;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Application.Services
{
    public class PriceListService : IPriceListService
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;

        public PriceListService(ApplicationDbContext context, ITenantService tenantService)
        {
            _context = context;
            _tenantService = tenantService;
        }

        public async Task<PriceListDto> CreateAsync(CreatePriceListDto dto)
        {
            var storeId = _tenantService.GetCurrentStoreId();

            var entity = new PriceList
            {
                BranchId = dto.BranchId,
                StoreId = storeId ?? 0,
                PriceListName = dto.PriceListName,
                AdjustmentType = dto.AdjustmentType,
                AdjustmentValue = dto.AdjustmentValue,
                PriceListType = dto.PriceListType,
                BaseValue = dto.BaseValue,
                BaseValueType = dto.BaseValueType,
                CreatedAt = DateTime.Now
            };

            _context.PriceLists.Add(entity);
            await _context.SaveChangesAsync();

            return MapToDto(entity);
        }

        public async Task<List<PriceListDto>> GetByBranchAsync(int branchId)
        {
            var storeId = _tenantService.GetCurrentStoreId();

            var priceLists = await _context.PriceLists
                .Where(p => p.BranchId == branchId && p.StoreId == storeId)
                .OrderByDescending(p => p.CreatedAt)
                .ToListAsync();

            return priceLists.Select(MapToDto).ToList();
        }

        public async Task<List<PriceListNameDto>> GetPriceListNamesAsync(int branchId)
        {
            var storeId = _tenantService.GetCurrentStoreId();

            var priceLists = await _context.PriceLists
                .Where(p => p.BranchId == branchId && p.StoreId == storeId)
                .OrderByDescending(p => p.CreatedAt)
                .Select(p => new PriceListNameDto
                {
                    Id = p.Id,
                    PriceListName = p.PriceListName
                })
                .ToListAsync();

            priceLists.Insert(0, new PriceListNameDto { Id = 0, PriceListName = "Default" });

            return priceLists;
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var storeId = _tenantService.GetCurrentStoreId();

            var entity = await _context.PriceLists
                .FirstOrDefaultAsync(p => p.Id == id && p.StoreId == storeId);

            if (entity == null) return false;

            _context.PriceLists.Remove(entity);
            await _context.SaveChangesAsync();
            return true;
        }

        private static PriceListDto MapToDto(PriceList entity)
        {
            return new PriceListDto
            {
                Id = entity.Id,
                BranchId = entity.BranchId,
                PriceListName = entity.PriceListName,
                AdjustmentType = entity.AdjustmentType.ToString(),
                AdjustmentValue = entity.AdjustmentValue,
                PriceListType = entity.PriceListType.ToString(),
                BaseValue = entity.BaseValue.ToString(),
                BaseValueType = entity.BaseValueType.ToString(),
                CreatedAt = entity.CreatedAt
            };
        }
    }
}
