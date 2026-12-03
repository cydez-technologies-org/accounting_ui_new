using BillingManagementSystem.Application.Dtos.BranchBarcodeSetting;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Application.Services
{
    public class BranchBarcodeSettingService : IBranchBarcodeSettingService
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;

        public BranchBarcodeSettingService(ApplicationDbContext context, ITenantService tenantService)
        {
            _context = context;
            _tenantService = tenantService;
        }

        public async Task<BranchBarcodeSettingDto?> GetByBranchIdAsync(int branchId)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (storeId == null) return null;

            var setting = await _context.BranchBarcodeSettings
                .FirstOrDefaultAsync(s => s.BranchId == branchId && s.StoreId == storeId);

            if (setting == null)
            {
                // Auto-create default setting for branches that don't have one yet
                var branchExists = await _context.Branches
                    .AnyAsync(b => b.Id == branchId && b.StoreId == storeId);

                if (!branchExists) return null;

                setting = new BranchBarcodeSetting
                {
                    BranchId = branchId,
                    StoreId = storeId.Value,
                    BarcodePrefix = "BAR",
                    StartingNumber = 1
                };

                _context.BranchBarcodeSettings.Add(setting);
                await _context.SaveChangesAsync();
            }

            return MapToDto(setting);
        }

        public async Task<bool> UpdateAsync(int branchId, UpdateBranchBarcodeSettingDto dto)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var setting = await _context.BranchBarcodeSettings
                .FirstOrDefaultAsync(s => s.BranchId == branchId && s.StoreId == storeId);

            if (setting == null) return false;

            setting.BarcodePrefix = dto.BarcodePrefix;
            setting.StartingNumber = dto.StartingNumber;
            setting.UpdatedAt = DateTime.Now;

            await _context.SaveChangesAsync();
            return true;
        }

        private static BranchBarcodeSettingDto MapToDto(BranchBarcodeSetting setting)
        {
            return new BranchBarcodeSettingDto
            {
                Id = setting.Id,
                BranchId = setting.BranchId,
                StoreId = setting.StoreId,
                BarcodePrefix = setting.BarcodePrefix,
                StartingNumber = setting.StartingNumber
            };
        }
    }
}
