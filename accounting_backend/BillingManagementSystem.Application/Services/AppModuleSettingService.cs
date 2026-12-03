using BillingManagementSystem.Application.Dtos.AppModuleSetting;
using BillingManagementSystem.Application.Dtos.Category;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Application.Services
{
    public class AppModuleSettingService : IAppModuleSettingService
    {
        private const string IceBlockCategoryName = "Ice Block";

        private readonly ApplicationDbContext _db;
        private readonly ITenantService _tenantService;
        private readonly ICategoryService _categoryService;

        public AppModuleSettingService(ApplicationDbContext db, ITenantService tenantService, ICategoryService categoryService)
        {
            _db = db;
            _tenantService = tenantService;
            _categoryService = categoryService;
        }

        public async Task<AppModuleSettingDto> GetAsync()
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var entity = await _db.AppModuleSettings
                .FirstOrDefaultAsync(x => x.StoreId == storeId);

            if (entity == null)
            {
                return new AppModuleSettingDto
                {
                    RentalModule = false,
                    LaundryModule = false,
                    OnlineStoreModule = false,
                    ServiceRegisterModule = false,
                    OpticalModule = false,
                    ResortModule = false,
                    CrmModule = false,
                    SaloonModule = false,
                    AttendanceModule = false,
                    CakeOrderModule = false,
                    IceProductionModule = false
                };
            }

            return new AppModuleSettingDto
            {
                RentalModule = entity.RentalModule,
                LaundryModule = entity.LaundryModule,
                OnlineStoreModule = entity.OnlineStoreModule,
                ServiceRegisterModule = entity.ServiceRegisterModule,
                OpticalModule = entity.OpticalModule,
                ResortModule = entity.ResortModule,
                CrmModule = entity.CrmModule,
                SaloonModule = entity.SaloonModule,
                AttendanceModule = entity.AttendanceModule,
                CakeOrderModule = entity.CakeOrderModule,
                IceProductionModule = entity.IceProductionModule
            };
        }

        public async Task<AppModuleSettingDto> SaveAsync(AppModuleSettingDto dto)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var entity = await _db.AppModuleSettings
                .FirstOrDefaultAsync(x => x.StoreId == storeId);

            if (entity == null)
            {
                entity = new AppModuleSetting
                {
                    StoreId = storeId,
                    RentalModule = dto.RentalModule,
                    LaundryModule = dto.LaundryModule,
                    OnlineStoreModule = dto.OnlineStoreModule,
                    ServiceRegisterModule = dto.ServiceRegisterModule,
                    OpticalModule = dto.OpticalModule,
                    ResortModule = dto.ResortModule,
                    CrmModule = dto.CrmModule,
                    SaloonModule = dto.SaloonModule,
                    AttendanceModule = dto.AttendanceModule,
                    CakeOrderModule = dto.CakeOrderModule,
                    IceProductionModule = dto.IceProductionModule
                };
                _db.AppModuleSettings.Add(entity);
            }
            else
            {
                entity.RentalModule = dto.RentalModule;
                entity.LaundryModule = dto.LaundryModule;
                entity.OnlineStoreModule = dto.OnlineStoreModule;
                entity.ServiceRegisterModule = dto.ServiceRegisterModule;
                entity.OpticalModule = dto.OpticalModule;
                entity.ResortModule = dto.ResortModule;
                entity.CrmModule = dto.CrmModule;
                entity.SaloonModule = dto.SaloonModule;
                entity.AttendanceModule = dto.AttendanceModule;
                entity.CakeOrderModule = dto.CakeOrderModule;
                entity.IceProductionModule = dto.IceProductionModule;
                _db.AppModuleSettings.Update(entity);
            }

            await _db.SaveChangesAsync();

            // When the Ice Production module is enabled, ensure the default
            // "Ice Block" category exists for the store (shared across all branches).
            if (entity.IceProductionModule)
            {
                await EnsureIceBlockCategoryAsync();
            }

            return new AppModuleSettingDto
            {
                RentalModule = entity.RentalModule,
                LaundryModule = entity.LaundryModule,
                OnlineStoreModule = entity.OnlineStoreModule,
                ServiceRegisterModule = entity.ServiceRegisterModule,
                OpticalModule = entity.OpticalModule,
                ResortModule = entity.ResortModule,
                CrmModule = entity.CrmModule,
                SaloonModule = entity.SaloonModule,
                AttendanceModule = entity.AttendanceModule,
                CakeOrderModule = entity.CakeOrderModule,
                IceProductionModule = entity.IceProductionModule
            };
        }

        private async Task EnsureIceBlockCategoryAsync()
        {
            var categories = await _categoryService.GetAllAsync();
            var alreadyExists = categories.Any(c =>
                string.Equals(c.CategoryName, IceBlockCategoryName, StringComparison.OrdinalIgnoreCase));

            if (!alreadyExists)
            {
                await _categoryService.CreateAsync(new CreateCategoryDto { CategoryName = IceBlockCategoryName });
            }
        }
    }
}
