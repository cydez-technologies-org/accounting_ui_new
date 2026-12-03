using BillingManagementSystem.Application.Dtos.IceRack;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Application.Services
{
    public class IceProductionTimingService : IIceProductionTimingService
    {
        private readonly ApplicationDbContext _db;
        private readonly ITenantService _tenantService;

        public IceProductionTimingService(ApplicationDbContext db, ITenantService tenantService)
        {
            _db = db;
            _tenantService = tenantService;
        }

        public async Task<IceProductionTimingDto> GetAsync(int? branchId)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var entity = await _db.IceProductionTimings
                .FirstOrDefaultAsync(x => x.StoreId == storeId && x.BranchId == branchId);

            if (entity == null)
            {
                return new IceProductionTimingDto
                {
                    BranchId = branchId,
                    NotSaleableFromHour = 0,
                    NotSaleableToHour = 0,
                    HalfProductionFromHour = 0,
                    HalfProductionToHour = 0,
                    FullProductionFromHour = 0
                };
            }

            return new IceProductionTimingDto
            {
                BranchId = entity.BranchId,
                NotSaleableFromHour = entity.NotSaleableFromHour,
                NotSaleableToHour = entity.NotSaleableToHour,
                HalfProductionFromHour = entity.HalfProductionFromHour,
                HalfProductionToHour = entity.HalfProductionToHour,
                FullProductionFromHour = entity.FullProductionFromHour
            };
        }

        public async Task<IceProductionTimingDto> SaveAsync(IceProductionTimingDto dto)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var entity = await _db.IceProductionTimings
                .FirstOrDefaultAsync(x => x.StoreId == storeId && x.BranchId == dto.BranchId);

            if (entity == null)
            {
                entity = new IceProductionTiming
                {
                    StoreId = storeId,
                    BranchId = dto.BranchId,
                    NotSaleableFromHour = dto.NotSaleableFromHour,
                    NotSaleableToHour = dto.NotSaleableToHour,
                    HalfProductionFromHour = dto.HalfProductionFromHour,
                    HalfProductionToHour = dto.HalfProductionToHour,
                    FullProductionFromHour = dto.FullProductionFromHour
                };
                _db.IceProductionTimings.Add(entity);
            }
            else
            {
                entity.NotSaleableFromHour = dto.NotSaleableFromHour;
                entity.NotSaleableToHour = dto.NotSaleableToHour;
                entity.HalfProductionFromHour = dto.HalfProductionFromHour;
                entity.HalfProductionToHour = dto.HalfProductionToHour;
                entity.FullProductionFromHour = dto.FullProductionFromHour;
                _db.IceProductionTimings.Update(entity);
            }

            await _db.SaveChangesAsync();

            return new IceProductionTimingDto
            {
                BranchId = entity.BranchId,
                NotSaleableFromHour = entity.NotSaleableFromHour,
                NotSaleableToHour = entity.NotSaleableToHour,
                HalfProductionFromHour = entity.HalfProductionFromHour,
                HalfProductionToHour = entity.HalfProductionToHour,
                FullProductionFromHour = entity.FullProductionFromHour
            };
        }
    }
}
