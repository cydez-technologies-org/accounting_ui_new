using BillingManagementSystem.Application.Dtos.SubRack;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Application.Services
{
    public class SubRackService : ISubRackService
    {
        private readonly ApplicationDbContext _db;
        private readonly ITenantService _tenantService;

        public SubRackService(ApplicationDbContext db, ITenantService tenantService)
        {
            _db = db;
            _tenantService = tenantService;
        }

        public async Task<List<SubRackDto>> GetAllAsync()
        {
            var storeId = _tenantService.GetCurrentStoreId();
            return await _db.SubRacks
                .Where(x => x.StoreId == storeId)
                .OrderBy(x => x.SubRackId)
                .Select(x => new SubRackDto
                {
                    SubRackId = x.SubRackId,
                    RackId = x.RackId,
                    SubRackName = x.SubRackName
                })
                .ToListAsync();
        }

        public async Task<SubRackDto?> GetByIdAsync(int subRackId)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var entity = await _db.SubRacks
                .FirstOrDefaultAsync(x => x.SubRackId == subRackId && x.StoreId == storeId);

            if (entity == null)
                return null;

            return new SubRackDto
            {
                SubRackId = entity.SubRackId,
                RackId = entity.RackId,
                SubRackName = entity.SubRackName
            };
        }

        public async Task<List<SubRackDto>> GetByRackIdAsync(int rackId)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            return await _db.SubRacks
                .Where(x => x.RackId == rackId && x.StoreId == storeId)
                .OrderBy(x => x.SubRackId)
                .Select(x => new SubRackDto
                {
                    SubRackId = x.SubRackId,
                    RackId = x.RackId,
                    SubRackName = x.SubRackName
                })
                .ToListAsync();
        }

        public async Task<SubRackDto?> CreateAsync(SaveSubRackDto dto)
        {
            var storeId = _tenantService.GetCurrentStoreId();

            var rack = await _db.IceRacks
                .FirstOrDefaultAsync(x => x.RackId == dto.RackId && x.StoreId == storeId);
            if (rack == null)
                return null;

            var entity = new SubRack
            {
                StoreId = storeId,
                RackId = dto.RackId,
                SubRackName = dto.SubRackName
            };

            _db.SubRacks.Add(entity);
            rack.SubRackCount++;
            await _db.SaveChangesAsync();

            return new SubRackDto
            {
                SubRackId = entity.SubRackId,
                RackId = entity.RackId,
                SubRackName = entity.SubRackName
            };
        }

        public async Task<SubRackDto?> UpdateAsync(int subRackId, SaveSubRackDto dto)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var entity = await _db.SubRacks
                .FirstOrDefaultAsync(x => x.SubRackId == subRackId && x.StoreId == storeId);

            if (entity == null)
                return null;

            var rackExists = await _db.IceRacks
                .AnyAsync(x => x.RackId == dto.RackId && x.StoreId == storeId);
            if (!rackExists)
                return null;

            entity.RackId = dto.RackId;
            entity.SubRackName = dto.SubRackName;
            await _db.SaveChangesAsync();

            return new SubRackDto
            {
                SubRackId = entity.SubRackId,
                RackId = entity.RackId,
                SubRackName = entity.SubRackName
            };
        }

        public async Task<bool> DeleteAsync(int subRackId)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var entity = await _db.SubRacks
                .FirstOrDefaultAsync(x => x.SubRackId == subRackId && x.StoreId == storeId);

            if (entity == null)
                return false;

            var rack = await _db.IceRacks
                .FirstOrDefaultAsync(x => x.RackId == entity.RackId && x.StoreId == storeId);

            _db.SubRacks.Remove(entity);
            if (rack != null && rack.SubRackCount > 0)
                rack.SubRackCount--;

            await _db.SaveChangesAsync();
            return true;
        }
    }
}
