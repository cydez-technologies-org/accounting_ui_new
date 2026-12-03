using BillingManagementSystem.Application.Dtos.AppModuleSetting;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IAppModuleSettingService
    {
        Task<AppModuleSettingDto> GetAsync();
        Task<AppModuleSettingDto> SaveAsync(AppModuleSettingDto dto);
    }
}
