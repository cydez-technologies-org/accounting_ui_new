using BillingManagementSystem.Application.Dtos.HomeModuleSetting;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IHomeModuleSettingService
    {
        Task<HomeModuleSettingDto> GetAsync();
        Task<HomeModuleSettingDto> SaveAsync(HomeModuleSettingDto dto);
    }
}
