using BillingManagementSystem.Application.Dtos.LaundryPriceList;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Application.Services
{
    public class LaundryPriceListService : ILaundryPriceListService
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;

        public LaundryPriceListService(ApplicationDbContext context, ITenantService tenantService)
        {
            _context = context;
            _tenantService = tenantService;
        }

        public async Task<LaundryPriceListDto> CreateAsync(CreateLaundryPriceListDto dto)
        {
            var storeId = _tenantService.GetCurrentStoreId();

            var entity = new LaundryPriceList
            {
                BranchId = dto.BranchId,
                StoreId = storeId ?? 0,
                PriceListName = dto.PriceListName,
                AdjustmentType = dto.AdjustmentType,
                AdjustmentValue = dto.AdjustmentValue,
                PriceListType = dto.PriceListType,
                BaseValueType = dto.BaseValueType,
                CreatedAt = DateTime.Now
            };

            _context.LaundryPriceLists.Add(entity);
            await _context.SaveChangesAsync();

            return MapToDto(entity);
        }

        public async Task<List<LaundryPriceListDto>> GetByBranchAsync(int branchId)
        {
            var storeId = _tenantService.GetCurrentStoreId();

            var priceLists = await _context.LaundryPriceLists
                .Where(p => p.BranchId == branchId && p.StoreId == storeId)
                .OrderByDescending(p => p.CreatedAt)
                .ToListAsync();

            return priceLists.Select(MapToDto).ToList();
        }

        public async Task<List<LaundryPriceListNameDto>> GetPriceListNamesAsync(int branchId)
        {
            var storeId = _tenantService.GetCurrentStoreId();

            var priceLists = await _context.LaundryPriceLists
                .Where(p => p.BranchId == branchId && p.StoreId == storeId)
                .OrderByDescending(p => p.CreatedAt)
                .Select(p => new LaundryPriceListNameDto
                {
                    Id = p.Id,
                    PriceListName = p.PriceListName
                })
                .ToListAsync();

            priceLists.Insert(0, new LaundryPriceListNameDto { Id = 0, PriceListName = "Default" });

            return priceLists;
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var storeId = _tenantService.GetCurrentStoreId();

            var entity = await _context.LaundryPriceLists
                .FirstOrDefaultAsync(p => p.Id == id && p.StoreId == storeId);

            if (entity == null) return false;

            _context.LaundryPriceLists.Remove(entity);
            await _context.SaveChangesAsync();
            return true;
        }

        private static LaundryPriceListDto MapToDto(LaundryPriceList entity)
        {
            return new LaundryPriceListDto
            {
                Id = entity.Id,
                BranchId = entity.BranchId,
                PriceListName = entity.PriceListName,
                AdjustmentType = entity.AdjustmentType.ToString(),
                AdjustmentValue = entity.AdjustmentValue,
                PriceListType = entity.PriceListType.ToString(),
                BaseValue = "LaundryRate",
                BaseValueType = entity.BaseValueType.ToString(),
                CreatedAt = entity.CreatedAt
            };
        }
    }
}
