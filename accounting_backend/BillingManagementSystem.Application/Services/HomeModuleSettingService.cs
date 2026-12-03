using BillingManagementSystem.Application.Dtos.HomeModuleSetting;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Application.Services
{
    public class HomeModuleSettingService : IHomeModuleSettingService
    {
        private readonly ApplicationDbContext _db;
        private readonly ITenantService _tenantService;
        private readonly UserModuleService _userModuleService;

        public HomeModuleSettingService(ApplicationDbContext db, ITenantService tenantService, UserModuleService userModuleService)
        {
            _db = db;
            _tenantService = tenantService;
            _userModuleService = userModuleService;
        }

        public async Task<HomeModuleSettingDto> GetAsync()
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var entity = await _db.HomeModuleSettings
                .FirstOrDefaultAsync(x => x.StoreId == storeId);

            if (entity == null)
            {
                return await GetDefaultForCurrentUserAsync(storeId);
            }

            return ToDto(entity);
        }

        public async Task<HomeModuleSettingDto> SaveAsync(HomeModuleSettingDto dto)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var normalized = Normalize(dto);

            var entity = await _db.HomeModuleSettings
                .FirstOrDefaultAsync(x => x.StoreId == storeId);

            if (entity == null)
            {
                entity = new HomeModuleSetting { StoreId = storeId };
                _db.HomeModuleSettings.Add(entity);
            }

            entity.RetailModule = normalized.RetailModule;
            entity.RentalModule = normalized.RentalModule;
            entity.LaundryModule = normalized.LaundryModule;
            entity.ServiceRegisterModule = normalized.ServiceRegisterModule;
            entity.KotModule = normalized.KotModule;
            entity.ResortModule = normalized.ResortModule;
            entity.CrmModule = normalized.CrmModule;

            await _db.SaveChangesAsync();

            return ToDto(entity);
        }

        private async Task<HomeModuleSettingDto> GetDefaultForCurrentUserAsync(int? storeId)
        {
            var userId = _tenantService.GetCurrentUserId();
            string? businessModule = null;

            if (!string.IsNullOrEmpty(userId) && storeId.HasValue)
            {
                var userModules = await _userModuleService.GetUserModulesAsync(userId, storeId.Value);
                businessModule = userModules
                    .Where(m => m.IsActive)
                    .Select(m => m.ModuleName)
                    .FirstOrDefault(n =>
                        string.Equals(n, "Retail", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(n, "kitchen_order_ticket", StringComparison.OrdinalIgnoreCase));
            }

            return new HomeModuleSettingDto
            {
                RetailModule = string.Equals(businessModule, "Retail", StringComparison.OrdinalIgnoreCase),
                KotModule = string.Equals(businessModule, "kitchen_order_ticket", StringComparison.OrdinalIgnoreCase)
            };
        }

        private static HomeModuleSettingDto Normalize(HomeModuleSettingDto dto)
        {
            var flags = new (string Name, bool Value)[]
            {
                (nameof(HomeModuleSettingDto.RetailModule), dto.RetailModule),
                (nameof(HomeModuleSettingDto.RentalModule), dto.RentalModule),
                (nameof(HomeModuleSettingDto.LaundryModule), dto.LaundryModule),
                (nameof(HomeModuleSettingDto.ServiceRegisterModule), dto.ServiceRegisterModule),
                (nameof(HomeModuleSettingDto.KotModule), dto.KotModule),
                (nameof(HomeModuleSettingDto.ResortModule), dto.ResortModule),
                (nameof(HomeModuleSettingDto.CrmModule), dto.CrmModule),
            };

            var active = flags.FirstOrDefault(f => f.Value).Name;

            return new HomeModuleSettingDto
            {
                RetailModule = active == nameof(HomeModuleSettingDto.RetailModule),
                RentalModule = active == nameof(HomeModuleSettingDto.RentalModule),
                LaundryModule = active == nameof(HomeModuleSettingDto.LaundryModule),
                ServiceRegisterModule = active == nameof(HomeModuleSettingDto.ServiceRegisterModule),
                KotModule = active == nameof(HomeModuleSettingDto.KotModule),
                ResortModule = active == nameof(HomeModuleSettingDto.ResortModule),
                CrmModule = active == nameof(HomeModuleSettingDto.CrmModule),
            };
        }

        private static HomeModuleSettingDto ToDto(HomeModuleSetting entity)
        {
            return new HomeModuleSettingDto
            {
                RetailModule = entity.RetailModule,
                RentalModule = entity.RentalModule,
                LaundryModule = entity.LaundryModule,
                ServiceRegisterModule = entity.ServiceRegisterModule,
                KotModule = entity.KotModule,
                ResortModule = entity.ResortModule,
                CrmModule = entity.CrmModule
            };
        }
    }
}
